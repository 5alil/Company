using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Workflow.Application.Configuration;
using Workflow.Application.Features;
using Workflow.Application.Ports;

namespace Workflow.Infrastructure.Workers;

/// <summary>
/// The rounds every pod runs, with no leader. A due timer is claimed with a lease, so of several pods one fires it;
/// the row version of its case decides between a timer and a person who act at the same moment.
/// </summary>
internal sealed class WorkerRounds(IServiceScopeFactory scopes, TimeProvider time, WorkflowOptions options, ILogger<WorkerRounds> logger)
{
    private readonly string _owner = $"{Environment.MachineName}:{Guid.NewGuid():N}";

    /// <summary>Fires the timers that are due, each in its own unit of work. Answers how many it fired.</summary>
    public async Task<int> FireDueTimersAsync(CancellationToken cancellationToken)
    {
        var workers = options.Workers;
        var now = time.GetUtcNow().UtcDateTime;
        var claimed = await InScopeAsync(store => store.ClaimDueTimersAsync(_owner, now, now.AddSeconds(workers.LeaseSeconds), workers.TimerBatch, cancellationToken));
        var fired = 0;
        foreach (var (timerId, caseId) in claimed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? failure = null;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<TimerService>().FireAsync(caseId, timerId, cancellationToken);
                if (result.IsSuccess)
                {
                    fired++;
                }
                else
                {
                    failure = string.Join(", ", result.Errors.Select(error => error.Code));
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone changed the case at the same moment: the timer is free again and the next round tries it.
                await InScopeAsync(async store =>
                {
                    await store.ReleaseTimerAsync(timerId, _owner, cancellationToken);
                    return true;
                });
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Timer {TimerId} of case {CaseId} failed", timerId, caseId);
                failure = exception.Message;
            }

            if (failure is { } error)
            {
                await InScopeAsync(async store =>
                {
                    await store.PostponeTimerAsync(
                        timerId,
                        time.GetUtcNow().UtcDateTime,
                        TimeSpan.FromSeconds(workers.TimerBackoffSeconds),
                        TimeSpan.FromSeconds(workers.TimerMaxBackoffSeconds),
                        workers.MaxTimerAttempts,
                        error,
                        cancellationToken);
                    return true;
                });
            }
        }

        return fired;
    }

    /// <summary>
    /// Drops the kept messages that expired, and gives the messages kept for a business key to the case that has
    /// opened for it since. Answers how many keys found their case.
    /// </summary>
    public async Task<int> OfferKeptMessagesAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var keys = await InScopeAsync(async store =>
        {
            await store.DeleteExpiredMessagesAsync(now, cancellationToken);
            return await store.KeysWithKeptMessagesAsync(options.Workers.TimerBatch, cancellationToken);
        });
        var adopted = 0;
        foreach (var (definitionKey, scope, businessKey) in keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var unit = scopes.CreateAsyncScope();
                if (await unit.ServiceProvider.GetRequiredService<TimerService>().AdoptKeptAsync(definitionKey, scope, businessKey, cancellationToken))
                {
                    adopted++;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogDebug("The case of {DefinitionKey} {BusinessKey} changed meanwhile; its kept messages wait for the next pass", definitionKey, businessKey);
            }
        }

        return adopted;
    }

    private async Task<T> InScopeAsync<T>(Func<IWorkflowStore, Task<T>> body)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await body(scope.ServiceProvider.GetRequiredService<IWorkflowStore>());
    }
}

/// <summary>Runs the rounds on this pod until it stops.</summary>
internal sealed class WorkflowWorker(WorkerRounds rounds, WorkflowOptions options, TimeProvider time, ILogger<WorkflowWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Workers.Enabled)
        {
            return;
        }

        using var ticks = new PeriodicTimer(TimeSpan.FromSeconds(options.Workers.TimerPollSeconds), time);
        var nextMessagePass = time.GetUtcNow();
        try
        {
            while (await ticks.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await rounds.FireDueTimersAsync(stoppingToken);
                    if (time.GetUtcNow() >= nextMessagePass)
                    {
                        nextMessagePass = time.GetUtcNow().AddSeconds(options.Messages.PendingPassSeconds);
                        await rounds.OfferKeptMessagesAsync(stoppingToken);
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "A round of the workflow worker failed; the next one runs as planned");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The pod is stopping: a lease that is left runs out by itself.
        }
    }
}
