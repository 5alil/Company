using Workflow.Domain.Cases;
using Workflow.Domain.Definitions;
using Workflow.Domain.Engine;

namespace Workflow.Application.Ports;

public enum TaskView
{
    /// <summary>The tasks the person holds.</summary>
    Mine,

    /// <summary>The Ready tasks the person is a candidate of.</summary>
    Available,
}

/// <summary>A person's row of the directory as a client system sends it.</summary>
public sealed record PersonRecord(
    string Source,
    Guid Subject,
    string? DisplayName,
    IReadOnlyList<(string Code, string Scope)> Groups,
    IReadOnlyList<(string Relation, Guid Manager)> Managers);

/// <summary>
/// Everything the service keeps. One instance is one unit of work: what a use case adds or changes is written by
/// <see cref="SaveAsync"/> in one transaction, together with the events of the outbox.
/// </summary>
public interface IWorkflowStore
{
    void Add(Definition definition);

    Task<Definition?> FindDefinitionAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The published version of a key at a scope.</summary>
    Task<Definition?> FindLiveDefinitionAsync(string key, string scope, CancellationToken cancellationToken);

    Task<Definition?> FindDefinitionVersionAsync(string key, string scope, int version, CancellationToken cancellationToken);

    /// <summary>The newest version of a key at a scope, whatever its status.</summary>
    Task<Definition?> FindNewestDefinitionAsync(string key, string scope, CancellationToken cancellationToken);

    /// <summary>The owner under which a key already exists, or null.</summary>
    Task<string?> OwnerOfKeyAsync(string key, CancellationToken cancellationToken);

    Task<IReadOnlyList<Definition>> ListDefinitionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> PublishedKeysAsync(CancellationToken cancellationToken);

    /// <summary>A case with its open tasks and jobs, ready for the engine.</summary>
    Task<CaseWork?> LoadCaseAsync(Guid caseId, CancellationToken cancellationToken);

    Task<Guid?> FindOpenCaseIdAsync(string openSlot, CancellationToken cancellationToken);

    Task<Guid?> CaseIdOfTaskAsync(Guid taskId, CancellationToken cancellationToken);

    Task<Guid?> CaseIdOfJobAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>Hands over what the engine made in one command: a new case, new tasks and jobs, history lines.</summary>
    void Track(CaseWork work, bool isNew);

    Task<IReadOnlyList<WorkflowCase>> ListCasesAsync(Guid? startedBy, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<HistoryEntry>> HistoryAsync(Guid caseId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkTask>> TasksOfCaseAsync(Guid caseId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkTask>> ListTasksAsync(TaskView view, Actor actor, int take, CancellationToken cancellationToken);

    /// <summary>The groups (`source:CODE`) of a person.</summary>
    Task<IReadOnlySet<string>> GroupsOfAsync(Guid subject, CancellationToken cancellationToken);

    Task<IReadOnlyList<ManagerLink>> ManagersOfAsync(IReadOnlyCollection<Guid> subjects, CancellationToken cancellationToken);

    /// <summary>Replaces what one client system says about a person.</summary>
    Task ReplacePersonAsync(PersonRecord person, DateTime now, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Forgets every unsaved change: a refused command leaves nothing behind.</summary>
    void Discard();
}

/// <summary>The permission codes of the caller of the current request; empty outside a request.</summary>
public interface ICallerPermissions
{
    IReadOnlySet<string> Current { get; }
}
