using System.Collections.Frozen;
using Microsoft.EntityFrameworkCore;
using Workflow.Application.Ports;
using Workflow.Domain.Cases;
using Workflow.Domain.Definitions;
using Workflow.Domain.Definitions.Model;
using Workflow.Domain.Directory;
using Workflow.Domain.Engine;

namespace Workflow.Infrastructure.Persistence;

/// <summary>The store over the service's own schema. The scoped context is the unit of work.</summary>
internal sealed class EfWorkflowStore(WorkflowDbContext db) : IWorkflowStore
{
    public void Add(Definition definition) => db.Definitions.Add(definition);

    public Task<Definition?> FindDefinitionAsync(Guid id, CancellationToken cancellationToken) =>
        db.Definitions.FirstOrDefaultAsync(definition => definition.Id == id, cancellationToken);

    public Task<Definition?> FindLiveDefinitionAsync(string key, string scope, CancellationToken cancellationToken)
    {
        var slot = key + "|" + scope;
        return db.Definitions.FirstOrDefaultAsync(definition => definition.LiveSlot == slot, cancellationToken);
    }

    public Task<Definition?> FindDefinitionVersionAsync(string key, string scope, int version, CancellationToken cancellationToken) =>
        db.Definitions.FirstOrDefaultAsync(definition => definition.Key == key && definition.Scope == scope && definition.Version == version, cancellationToken);

    public Task<Definition?> FindNewestDefinitionAsync(string key, string scope, CancellationToken cancellationToken) =>
        db.Definitions.Where(definition => definition.Key == key && definition.Scope == scope)
            .OrderByDescending(definition => definition.Version)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<string?> OwnerOfKeyAsync(string key, CancellationToken cancellationToken) =>
        db.Definitions.Where(definition => definition.Key == key).Select(definition => definition.Owner).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Definition>> ListDefinitionsAsync(CancellationToken cancellationToken) =>
        await db.Definitions.AsNoTracking()
            .OrderBy(definition => definition.Key).ThenBy(definition => definition.Scope).ThenByDescending(definition => definition.Version)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> PublishedKeysAsync(CancellationToken cancellationToken) =>
        await db.Definitions.Where(definition => definition.Status == DefinitionStatus.Published)
            .Select(definition => definition.Key).Distinct().ToListAsync(cancellationToken);

    public async Task<CaseWork?> LoadCaseAsync(Guid caseId, CancellationToken cancellationToken)
    {
        var @case = await db.Cases.FirstOrDefaultAsync(candidate => candidate.Id == caseId, cancellationToken);
        if (@case is null)
        {
            return null;
        }

        var tasks = await db.Tasks
            .Where(task => task.CaseId == caseId && (task.Status == WorkTaskStatus.Ready || task.Status == WorkTaskStatus.Reserved))
            .OrderBy(task => task.CreatedAt)
            .ToListAsync(cancellationToken);
        var jobs = await db.Jobs.Where(job => job.CaseId == caseId && job.Status == WorkJobStatus.Ready).ToListAsync(cancellationToken);
        return new CaseWork(@case, tasks, jobs);
    }

    public Task<Guid?> FindOpenCaseIdAsync(string openSlot, CancellationToken cancellationToken) =>
        db.Cases.Where(@case => @case.OpenSlot == openSlot).Select(@case => (Guid?)@case.Id).FirstOrDefaultAsync(cancellationToken);

    public Task<Guid?> CaseIdOfTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        db.Tasks.Where(task => task.Id == taskId).Select(task => (Guid?)task.CaseId).FirstOrDefaultAsync(cancellationToken);

    public Task<Guid?> CaseIdOfJobAsync(Guid jobId, CancellationToken cancellationToken) =>
        db.Jobs.Where(job => job.Id == jobId).Select(job => (Guid?)job.CaseId).FirstOrDefaultAsync(cancellationToken);

    public void Track(CaseWork work, bool isNew)
    {
        if (isNew)
        {
            db.Cases.Add(work.Case);
        }

        db.Tasks.AddRange(work.NewTasks);
        db.Jobs.AddRange(work.NewJobs);
        db.History.AddRange(work.History);
    }

    public async Task<IReadOnlyList<WorkflowCase>> ListCasesAsync(Guid? startedBy, int take, CancellationToken cancellationToken) =>
        await db.Cases.AsNoTracking()
            .Where(@case => startedBy == null || @case.StartedBy == startedBy)
            .OrderByDescending(@case => @case.StartedAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HistoryEntry>> HistoryAsync(Guid caseId, CancellationToken cancellationToken) =>
        await db.History.AsNoTracking().Where(line => line.CaseId == caseId).OrderBy(line => line.Seq).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WorkTask>> TasksOfCaseAsync(Guid caseId, CancellationToken cancellationToken) =>
        await db.Tasks.AsNoTracking().Where(task => task.CaseId == caseId).OrderBy(task => task.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WorkTask>> ListTasksAsync(TaskView view, Actor actor, int take, CancellationToken cancellationToken)
    {
        var id = actor.Id.ToString("D");
        var groups = actor.Groups.ToList();
        var permissions = actor.Permissions.ToList();
        var tasks = view == TaskView.Mine
            ? db.Tasks.Where(task => task.Status == WorkTaskStatus.Reserved && task.Assignee == actor.Id)
            : db.Tasks.Where(task => task.Status == WorkTaskStatus.Ready && task.Candidates.Any(candidate =>
                (candidate.Kind == CandidateKind.User && candidate.Value == id)
                || (candidate.Kind == CandidateKind.Group && groups.Contains(candidate.Value))
                || (candidate.Kind == CandidateKind.Permission && permissions.Contains(candidate.Value))));
        return await tasks.AsNoTracking()
            .OrderByDescending(task => task.Priority).ThenBy(task => task.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<string>> GroupsOfAsync(Guid subject, CancellationToken cancellationToken) =>
        (await db.Memberships.AsNoTracking().Where(membership => membership.Subject == subject).ToListAsync(cancellationToken))
            .Select(membership => membership.Qualified)
            .ToFrozenSet(StringComparer.Ordinal);

    public async Task<IReadOnlyList<ManagerLink>> ManagersOfAsync(IReadOnlyCollection<Guid> subjects, CancellationToken cancellationToken)
    {
        if (subjects.Count == 0)
        {
            return [];
        }

        var ids = subjects.ToList();
        return await db.Managers.AsNoTracking()
            .Where(relation => ids.Contains(relation.Subject))
            .Select(relation => new ManagerLink(relation.Subject, relation.Source, relation.Relation, relation.Manager))
            .ToListAsync(cancellationToken);
    }

    public async Task ReplacePersonAsync(PersonRecord person, DateTime now, CancellationToken cancellationToken)
    {
        var row = await db.People.FirstOrDefaultAsync(candidate => candidate.Subject == person.Subject, cancellationToken);
        if (row is null)
        {
            db.People.Add(new Person(person.Subject, person.DisplayName, now));
        }
        else
        {
            row.DisplayName = person.DisplayName ?? row.DisplayName;
            row.UpdatedAt = now;
        }

        var memberships = await db.Memberships
            .Where(membership => membership.Source == person.Source && membership.Subject == person.Subject)
            .ToListAsync(cancellationToken);
        var wanted = person.Groups.Distinct().ToList();
        db.Memberships.RemoveRange(memberships.Where(membership => !wanted.Contains((membership.GroupCode, membership.Scope))));
        db.Memberships.AddRange(wanted
            .Where(group => !memberships.Any(membership => membership.GroupCode == group.Code && membership.Scope == group.Scope))
            .Select(group => new GroupMembership(person.Source, person.Subject, group.Code, group.Scope)));

        var managers = await db.Managers
            .Where(relation => relation.Source == person.Source && relation.Subject == person.Subject)
            .ToListAsync(cancellationToken);
        db.Managers.RemoveRange(managers.Where(relation => person.Managers.All(manager => manager.Relation != relation.Relation)));
        foreach (var manager in person.Managers.DistinctBy(manager => manager.Relation))
        {
            if (managers.FirstOrDefault(relation => relation.Relation == manager.Relation) is { } existing)
            {
                existing.Manager = manager.Manager;
            }
            else
            {
                db.Managers.Add(new ManagerRelation(person.Source, person.Subject, manager.Relation, manager.Manager));
            }
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public void Discard() => db.ChangeTracker.Clear();
}
