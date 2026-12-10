using BB.Jobs.Execution;
using BB.Observability;
using BB.Observability.Errors;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;

namespace BB.Jobs.History;

/// <summary>
/// Writes every state Hangfire applies to a dispatcher job into JOB_RUNS (the run row, created at its first state) and
/// JOB_RUN_EVENTS (one row per change), D9. It runs inside Hangfire's state change but writes through the service's
/// DbContext, not Hangfire's transaction; both are the same database, so an Oracle outage stops both. A failed write is
/// tried once more, then logged with an error id; it never fails Hangfire's state change.
/// <para>
/// When a run enters Processing it also counts the attempt in the job parameter <c>Jobs.Attempt</c> (inside Hangfire's
/// transaction), which the dispatcher hands to the job.
/// </para>
/// </summary>
internal sealed partial class JobHistoryStateFilter(
    IJobHistoryStore store,
    JobFailureHandoff failures,
    TimeProvider timeProvider,
    ILogger<JobHistoryStateFilter> logger) : IApplyStateFilter
{
    private const string RetryReasonPrefix = "Retry attempt";

    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        var backgroundJob = context.BackgroundJob;
        if (backgroundJob is null || !DispatcherJob.TryRead(backgroundJob.Job, out var definitionId, out var inputJson))
        {
            return;
        }

        StateApplied(logger, context.NewState.Name, backgroundJob.Id, context.OldStateName);

        var handedOver = failures.Take(backgroundJob.Id);
        if (JobStateMapper.Map(context.NewState) is not { } state)
        {
            return;
        }

        int? attempt = null;
        if (state == JobRunState.Running)
        {
            attempt = (Parameter<int?>(context, JobParameters.Attempt, allowStale: false) ?? 0) + 1;
            SetAttempt(context, transaction, attempt.Value);
        }

        var failure = JobFailure.Find(handedOver, context.NewState);
        var change = new JobStateChange(
            backgroundJob.Id,
            definitionId,
            TriggerOf(context),
            Guid.TryParse(Parameter<string>(context, JobParameters.OperationId), out var operationId) ? operationId : Guid.Empty,
            inputJson,
            Parameter<string>(context, JobParameters.RequestedBy),
            DateTime.SpecifyKind(backgroundJob.CreatedAt, DateTimeKind.Utc),
            state,
            timeProvider.GetUtcNow().UtcDateTime,
            ReasonOf(context.NewState, failure),
            attempt,
            context.NewState is ScheduledState scheduled ? DateTime.SpecifyKind(scheduled.EnqueueAt, DateTimeKind.Utc) : null,
            context.NewState is ProcessingState processing ? processing.ServerId : null,
            failure?.ErrorId,
            failure?.Message);

        Write(change);
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        // The next state's OnStateApplied records the change.
    }

    private void Write(JobStateChange change)
    {
        try
        {
            store.RecordState(change);
            return;
        }
        catch (Exception first)
        {
            WriteRetried(logger, first, change.RunId, change.State);
        }

        try
        {
            store.RecordState(change);
        }
        catch (Exception second)
        {
            using (logger.BeginScope(new Dictionary<string, object> { [LogFields.ErrorId] = ErrorId.New().Value }))
            {
                WriteFailed(logger, second, change.RunId, change.State);
            }
        }
    }

    private static JobTrigger TriggerOf(ApplyStateContext context)
    {
        if (Enum.TryParse<JobTrigger>(Parameter<string>(context, JobParameters.Trigger), out var trigger))
        {
            return trigger;
        }

        return Parameter<string>(context, JobParameters.RecurringJobId) is not null ? JobTrigger.Recurring : JobTrigger.Manual;
    }

    /// <summary>
    /// Hangfire's reason, except after a failure: Hangfire's text then holds the raw exception message, so the safe
    /// message is used ("Retry attempt 1 of 3: &lt;safe message&gt;" for an automatic retry).
    /// </summary>
    private static string? ReasonOf(IState state, JobFailure? failure)
    {
        if (failure is null)
        {
            return state.Reason;
        }

        if (state is ScheduledState && state.Reason?.StartsWith(RetryReasonPrefix, StringComparison.Ordinal) == true)
        {
            var colon = state.Reason.IndexOf(':', StringComparison.Ordinal);
            return (colon > 0 ? state.Reason[..colon] : RetryReasonPrefix) + ": " + failure.Message;
        }

        return failure.Message;
    }

    private static void SetAttempt(ApplyStateContext context, IWriteOnlyTransaction transaction, int attempt)
    {
        var value = SerializationHelper.Serialize(attempt, SerializationOption.User);
        if (transaction is JobStorageTransaction storageTransaction && context.Storage.HasFeature(JobStorageFeatures.Transaction.SetJobParameter))
        {
            storageTransaction.SetJobParameter(context.BackgroundJob.Id, JobParameters.Attempt, value);
        }
        else
        {
            context.Connection.SetJobParameter(context.BackgroundJob.Id, JobParameters.Attempt, value);
        }
    }

    private static T? Parameter<T>(ApplyStateContext context, string name, bool allowStale = true)
    {
        try
        {
            return context.GetJobParameter<T>(name, allowStale);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A parameter BB.Jobs did not write: use the default.
            return default;
        }
    }

    [LoggerMessage(EventId = 3, Level = LogLevel.Debug, Message = "Hangfire state {NewState} applied to job {RunId} (was {OldState})")]
    private static partial void StateApplied(ILogger logger, string newState, string runId, string? oldState);

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Could not record state {State} of job run {RunId}; trying once more")]
    private static partial void WriteRetried(ILogger logger, Exception exception, string runId, JobRunState state);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Could not record state {State} of job run {RunId} in the run history; Hangfire's state is unaffected")]
    private static partial void WriteFailed(ILogger logger, Exception exception, string runId, JobRunState state);
}
