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
internal sealed class WorkerRounds(IServiceScopeFactory scopes, TimeProvider time, WorkflowOptions options, ILogger<WorkerRounds> logger) : IBackgroundRounds
{
    public const string Timers = "timers";
    public const string Messages = "messages";

    private readonly string _owner = $"{Environment.MachineName}:{Guid.NewGuid():N}";

    public IReadOnlyList<BackgroundRound> Rounds { get; } =
    [
        new(Timers, options.Workers.TimerPollSeconds, "Fires the timers that are due: timer transitions, task deadlines, escalation entries, job timeouts and job retries."),
        new(Messages, options.Messages.PendingPassSeconds, "Drops the kept messages that expired, and gives the ones kept for a business key to the case that opened for it."),
    ];

    public async Task<int?> RunAsync(string name, CancellationToken cancellationToken) => name switch
    {
        Timers => await FireDueTimersAsync(cancellationToken),
        Messages => await OfferKeptMessagesAsync(cancellationToken),
        _ => null,
    };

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
                var givenUp = await InScopeAsync(store => store.PostponeTimerAsync(
                    timerId,
                    time.GetUtcNow().UtcDateTime,
                    TimeSpan.FromSeconds(workers.TimerBackoffSeconds),
                    TimeSpan.FromSeconds(workers.TimerMaxBackoffSeconds),
                    workers.MaxTimerAttempts,
                    error,
                    cancellationToken));
                if (givenUp)
                {
                    await GiveUpAsync(caseId, timerId, error, cancellationToken);
                }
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

    /// <summary>A timer that failed too many times stops being tried; an incident on its case says so.</summary>
    private async Task GiveUpAsync(Guid caseId, Guid timerId, string error, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TimerService>().GiveUpAsync(caseId, timerId, error, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The incident of timer {TimerId} of case {CaseId} could not be written", timerId, caseId);
        }
    }

    private async Task<T> InScopeAsync<T>(Func<IWorkflowStore, Task<T>> body)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await body(scope.ServiceProvider.GetRequiredService<IWorkflowStore>());
    }
}

/// <summary>
/// Starts the rounds on this pod, each as often as it asks. It is one way to start them and holds no logic of its
/// own: with <c>Workflow:Workers:Enabled</c> false the pod starts none, and a scheduler outside the service starts
/// them through the API instead.
/// </summary>
internal sealed class WorkflowWorker(IBackgroundRounds rounds, WorkflowOptions options, TimeProvider time, ILogger<WorkflowWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Workers.Enabled)
        {
            return;
        }

        using var ticks = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, rounds.Rounds.Min(round => round.EverySeconds))), time);
        var due = rounds.Rounds.ToDictionary(round => round.Name, _ => time.GetUtcNow());
        try
        {
            while (await ticks.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var round in rounds.Rounds)
                {
                    if (time.GetUtcNow() < due[round.Name])
                    {
                        continue;
                    }

                    due[round.Name] = time.GetUtcNow().AddSeconds(round.EverySeconds);
                    try
                    {
                        await rounds.RunAsync(round.Name, stoppingToken);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        logger.LogError(exception, "Round {Round} of the workflow worker failed; the next one runs as planned", round.Name);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The pod is stopping: a lease that is left runs out by itself.
        }
    }
}
