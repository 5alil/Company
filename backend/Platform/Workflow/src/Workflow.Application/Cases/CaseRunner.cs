using System.Collections.Concurrent;
using BB.Application.Messaging;
using BB.Domain;
using Workflow.Application.Configuration;
using Workflow.Application.Ports;
using Workflow.Contracts;
using Workflow.Contracts.Events;
using Workflow.Domain;
using Workflow.Domain.Data;
using Workflow.Domain.Definitions;
using Workflow.Domain.Definitions.Graph;
using Workflow.Domain.Definitions.Model;
using Workflow.Domain.Engine;

namespace Workflow.Application.Cases;

/// <summary>Compiled documents by version id. A published version never changes, so an entry is never stale.</summary>
public sealed class DefinitionCache
{
    private readonly ConcurrentDictionary<Guid, CompiledDefinition> _compiled = new();

    public CompiledDefinition Compile(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Status == DefinitionStatus.Draft
            ? Read(definition)
            : _compiled.GetOrAdd(definition.Id, _ => Read(definition));
    }

    private static CompiledDefinition Read(Definition definition)
    {
        var parsed = DefinitionParser.Parse(definition.Document);
        return parsed.IsSuccess
            ? new CompiledDefinition(parsed.Document)
            : throw new InvalidOperationException($"The stored document of definition {definition.Id} cannot be read.");
    }
}

/// <summary>
/// The one path every case command takes: load the case, build the engine's context, run the command, and write
/// the case, its new work, its history and its events in one transaction — or nothing at all.
/// </summary>
public sealed class CaseRunner(
    IWorkflowStore store,
    DefinitionCache definitions,
    IOutbox outbox,
    ICallerPermissions permissions,
    TimeProvider time,
    WorkflowOptions options)
{
    /// <summary>True when someone else saves the unit of work (the Kafka consumer saves with its inbox row).</summary>
    /// <summary>How many called definitions one command reads at most.</summary>
    private const int MaxCallable = 32;

    public bool DeferSave { get; set; }

    public DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<Actor> ActorAsync(Guid subject, CancellationToken cancellationToken) =>
        new(subject, await store.GroupsOfAsync(subject, cancellationToken), permissions.Current);

    /// <summary>
    /// What the engine needs for a command on a case of this definition: the definition, the other definitions the
    /// cases of its tree are pinned to, and the published ones its call steps may open.
    /// </summary>
    public async Task<EngineContext> ContextAsync(
        Definition definition,
        string scope,
        string? client,
        IReadOnlyCollection<Guid> people,
        IReadOnlyCollection<Guid> otherDefinitions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(otherDefinitions);
        var main = definitions.Compile(definition);
        var pinned = new Dictionary<Guid, PinnedDefinition>();
        foreach (var id in otherDefinitions.Where(id => id != definition.Id).Distinct())
        {
            var other = await store.FindDefinitionAsync(id, cancellationToken)
                ?? throw new InvalidOperationException($"A case of the tree is pinned to definition {id}, which does not exist.");
            pinned[id] = new PinnedDefinition(other.Id, other.Version, definitions.Compile(other));
        }

        // A called case can reach a call step of its own within the same command, so the definitions those open are read too.
        var callable = new Dictionary<string, PinnedDefinition>(StringComparer.Ordinal);
        var pending = new Queue<CompiledDefinition>([main, .. pinned.Values.Select(entry => entry.Compiled)]);
        while (pending.Count > 0 && callable.Count < MaxCallable)
        {
            foreach (var (key, version) in pending.Dequeue().CallTargets)
            {
                var name = version is { } number ? $"{key}@{number}" : key;
                if (callable.ContainsKey(name))
                {
                    continue;
                }

                var target = await CalledAsync(key, version, scope, cancellationToken)
                    ?? (scope == Definition.DefaultScope ? null : await CalledAsync(key, version, Definition.DefaultScope, cancellationToken));
                if (target is null || target.Status == DefinitionStatus.Draft)
                {
                    // The engine names the missing definition when the call step is entered.
                    continue;
                }

                var entry = new PinnedDefinition(target.Id, target.Version, definitions.Compile(target));
                callable[name] = entry;
                pending.Enqueue(entry.Compiled);
            }
        }

        return new EngineContext
        {
            Definition = main,
            DefinitionId = definition.Id,
            DefinitionVersion = definition.Version,
            Now = Now,
            MaxAutomaticSteps = options.Engine.MaxAutomaticSteps,
            JobTimeout = options.Jobs.GetDefaultTimeout(),
            JobRetries = options.Jobs.DefaultRetries,
            JobBackoff = options.Jobs.GetDefaultBackoff(),
            JobMaxBackoff = options.Jobs.GetMaxBackoff(),
            KeepMessagesFor = options.Messages.GetKeepFor(),
            Managers = await store.ManagersOfAsync(people, cancellationToken),
            Client = client,
            Pinned = pinned,
            Callable = callable,
        };
    }

    private Task<Definition?> CalledAsync(string key, int? version, string scope, CancellationToken cancellationToken) =>
        version is { } number
            ? store.FindDefinitionVersionAsync(key, scope, number, cancellationToken)
            : store.FindLiveDefinitionAsync(key, scope, cancellationToken);

    /// <summary>The case with the context of its pinned definition version.</summary>
    public async Task<(CaseWork Work, EngineContext Context)?> LoadAsync(Guid caseId, string? client, Actor? actor, CancellationToken cancellationToken)
    {
        var work = await store.LoadCaseAsync(caseId, cancellationToken);
        if (work is null)
        {
            return null;
        }

        var definition = await store.FindDefinitionAsync(work.Case.DefinitionId, cancellationToken)
            ?? throw new InvalidOperationException($"Case {caseId} is pinned to a definition that does not exist.");
        // The holders of the open tasks too: an escalation entry may ask for the manager of the holder.
        Guid?[] people = [work.Case.StartedBy, actor?.Id, .. work.Root.Tree().SelectMany(member => member.Tasks).Select(task => task.Assignee)];
        Guid[] others = [.. work.Root.Tree().Select(member => member.Case.DefinitionId).Distinct()];
        return (work, await ContextAsync(definition, work.Case.Scope, client, [.. people.OfType<Guid>().Distinct()], others, cancellationToken));
    }

    public async Task<Result<(CaseWork Work, EngineContext Context)>> RunAsync(
        Guid caseId,
        string? client,
        Actor? actor,
        Func<EngineContext, CaseWork, Result> command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await LoadAsync(caseId, client, actor, cancellationToken);
        if (loaded is not { } found)
        {
            return WorkflowErrors.Case.NotFound;
        }

        var result = command(found.Context, found.Work);
        if (result.IsFailure)
        {
            store.Discard();
            await RecordFaultAsync(caseId, client, result, cancellationToken);
            return Result.Failure<(CaseWork, EngineContext)>([.. result.Errors]);
        }

        await CommitAsync(found.Work, isNew: false, cancellationToken);
        return found;
    }

    /// <summary>
    /// A data error refused the command. Nothing of the command was kept; an incident on the case, as it is read
    /// again, says what happened, and counts the repeats while it stays open.
    /// </summary>
    private async Task RecordFaultAsync(Guid caseId, string? client, Result refused, CancellationToken cancellationToken)
    {
        var fault = refused.Errors.FirstOrDefault(error => error.Code == WorkflowErrors.Action.DataError.Code);
        if (fault is null || await LoadAsync(caseId, client, null, cancellationToken) is not { } fresh)
        {
            return;
        }

        var cut = fault.Message.IndexOf(": ", StringComparison.Ordinal);
        var cause = cut > 0 ? fault.Message[..cut] : "ValueInvalid";
        if (CaseEngine.RecordFault(fresh.Context, fresh.Work, cause, fault.Message).IsSuccess)
        {
            await CommitAsync(fresh.Work, isNew: false, cancellationToken);
        }
    }

    public async Task CommitAsync(CaseWork work, bool isNew, CancellationToken cancellationToken)
    {
        store.Track(work, isNew);
        FactPublisher.Publish(outbox, work);
        await SaveAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => DeferSave ? Task.CompletedTask : store.SaveAsync(cancellationToken);

    /// <summary>A JSON object as a map of values; null or empty text is an empty map.</summary>
    public static bool TryReadMap(string? json, out OrderedMap<DataValue> map)
    {
        map = OrderedMap<DataValue>.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        if (DataValue.TryParse(json, out var value) && value.AsMap() is { } entries)
        {
            map = entries;
            return true;
        }

        return false;
    }
}

/// <summary>Turns what the engine reports into the events of the contract, in the outbox of the same transaction.</summary>
public static class FactPublisher
{
    /// <summary>The facts of every case of the tree the command touched, under the key of the tree.</summary>
    public static void Publish(IOutbox outbox, CaseWork work)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        ArgumentNullException.ThrowIfNull(work);
        // In the order things happened: a child that ends is told before the parent it lets go on.
        var told = work.Root.Tree()
            .SelectMany(member => member.Facts.Select(fact => (Member: member, Fact: fact)))
            .OrderBy(entry => entry.Fact.Order);
        foreach (var (member, fact) in told)
        {
            PublishCase(outbox, member, [fact]);
        }
    }

    private static void PublishCase(IOutbox outbox, CaseWork work, EngineFact[] facts)
    {
        var c = work.Case;
        var key = WorkflowKeys.Event(c.RootCaseId);
        foreach (var fact in facts)
        {
            var task = fact.Task;
            var job = fact.Job;
            switch (fact.Kind)
            {
                case FactKind.CaseStarted when !c.IsRoot:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new ChildCaseStarted(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, c.Scope, fact.ToStep ?? c.Step, c.StartedBy, c.StartedByClient));
                    break;
                case FactKind.CaseStarted:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseStarted(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, c.Scope, fact.ToStep ?? c.Step, c.StartedBy, c.StartedByClient));
                    break;
                case FactKind.StepChanged:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseStepChanged(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.FromStep ?? string.Empty, fact.ToStep ?? string.Empty, fact.Transition, fact.Trigger ?? string.Empty));
                    break;
                case FactKind.CaseCompleted when !c.IsRoot:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new ChildCaseCompleted(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.Outcome ?? string.Empty));
                    break;
                case FactKind.CaseCompleted:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseCompleted(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.Outcome ?? string.Empty));
                    break;
                case FactKind.CaseCancelled when !c.IsRoot:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new ChildCaseCancelled(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.Reason ?? string.Empty));
                    break;
                case FactKind.CaseCancelled:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseCancelled(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.Reason ?? string.Empty));
                    break;
                case FactKind.SignalRaised:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseSignalRaised(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.SignalType ?? string.Empty, fact.PayloadJson ?? "{}"));
                    break;
                case FactKind.TaskCreated when task is not null:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskCreated(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, task.Step, task.QueueCode, task.DueAt));
                    break;
                case FactKind.TaskAssigned when task is not null && fact.Subject is { } assignee:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskAssigned(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, assignee, null, fact.Cause ?? string.Empty));
                    break;
                case FactKind.TaskReleased when task is not null && fact.Subject is { } previous:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskReleased(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, previous, fact.Cause ?? string.Empty));
                    break;
                case FactKind.TaskCompleted when task is not null && fact.Subject is { } completedBy:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskCompleted(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, fact.Outcome ?? string.Empty, completedBy, null));
                    break;
                case FactKind.TaskCancelled when task is not null:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskCancelled(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id));
                    break;
                case FactKind.TaskOverdue when task is not null:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskOverdue(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, task.DueAt ?? fact.At));
                    break;
                case FactKind.TaskEscalated when task is not null:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskEscalated(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task.Id, fact.Entry ?? 0, fact.Action ?? string.Empty));
                    break;
                case FactKind.NotificationRequested when fact.Template is { } template:
                    outbox.Enqueue(WorkflowTopics.Tasks, key, new TaskNotificationRequested(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, task?.Id, template, [.. fact.Recipients.Select(person => new NotificationRecipient(person))]));
                    break;
                case FactKind.JobCreated when job is not null:
                    outbox.Enqueue(WorkflowTopics.Jobs, key, new JobCreated(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, job.Id, job.JobType, job.Attempt, job.Input, job.DeadlineAt));
                    break;
                case FactKind.CaseSuspended:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseSuspended(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, fact.Reason ?? string.Empty));
                    break;
                case FactKind.CaseResumed:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseResumed(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At));
                    break;
                case FactKind.IncidentRaised when fact.Incident is { } raised:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseIncidentRaised(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, raised.Id, raised.Kind.ToString(), raised.Cause));
                    break;
                case FactKind.IncidentResolved when fact.Incident is { } settled:
                    outbox.Enqueue(WorkflowTopics.Cases, key, new CaseIncidentResolved(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, settled.Id, fact.Resolution ?? string.Empty));
                    break;
                case FactKind.JobCancelled when job is not null:
                    outbox.Enqueue(WorkflowTopics.Jobs, key, new JobCancelled(c.Id, c.RootCaseId, c.ParentCaseId, c.BranchCode, c.DefinitionKey, c.DefinitionVersion, c.BusinessKey,
                        c.CommandKey, fact.Seq, fact.At, job.Id));
                    break;
                default:
                    break;
            }
        }
    }
}
