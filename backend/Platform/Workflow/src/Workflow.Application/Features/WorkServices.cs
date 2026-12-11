using BB.Domain;
using Workflow.Application.Cases;
using Workflow.Application.Models;
using Workflow.Application.Ports;
using Workflow.Domain;
using Workflow.Domain.Data;
using Workflow.Domain.Definitions;
using Workflow.Domain.Engine;

namespace Workflow.Application.Features;

/// <summary>What a person does with tasks: list, open, claim, release, complete.</summary>
public sealed class TaskService(IWorkflowStore store, CaseRunner runner)
{
    public async Task<IReadOnlyList<TaskDto>> ListAsync(TaskView view, Guid subject, int take, CancellationToken cancellationToken)
    {
        var actor = await runner.ActorAsync(subject, cancellationToken);
        return [.. (await store.ListTasksAsync(view, actor, Math.Clamp(take, 1, 200), cancellationToken)).Select(task => TaskDto.Of(task))];
    }

    /// <summary>A task with the actions the caller may take on it now.</summary>
    public async Task<Result<TaskDto>> GetAsync(Guid taskId, Guid subject, CancellationToken cancellationToken)
    {
        var actor = await runner.ActorAsync(subject, cancellationToken);
        if (await store.CaseIdOfTaskAsync(taskId, cancellationToken) is not { } caseId
            || await runner.LoadAsync(caseId, null, actor, cancellationToken) is not { } found)
        {
            return WorkflowErrors.Task.NotFound;
        }

        var task = found.Work.Tasks.FirstOrDefault(candidate => candidate.Id == taskId)
            ?? (await store.TasksOfCaseAsync(caseId, cancellationToken)).FirstOrDefault(candidate => candidate.Id == taskId);
        if (task is null)
        {
            return WorkflowErrors.Task.NotFound;
        }

        return TaskDto.Of(task, CaseService.MayWork(task, actor)
            ? [.. CaseEngine.Offered(found.Context, found.Work, actor, onTask: true).Select(ActionDto.Of)]
            : []);
    }

    public Task<Result<TaskDto>> ClaimAsync(Guid taskId, Guid subject, CancellationToken cancellationToken) =>
        RunAsync(taskId, subject, (context, work, actor) => CaseEngine.Claim(context, work, taskId, actor), cancellationToken);

    public Task<Result<TaskDto>> ReleaseAsync(Guid taskId, Guid subject, CancellationToken cancellationToken) =>
        RunAsync(taskId, subject, (context, work, actor) => CaseEngine.Release(context, work, taskId, actor), cancellationToken);

    public Task<Result<TaskDto>> CompleteAsync(Guid taskId, Guid subject, ActionInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!CaseRunner.TryReadMap(input.InputsJson, out var inputs))
        {
            return Task.FromResult<Result<TaskDto>>(WorkflowErrors.Action.InputsInvalid);
        }

        var action = new ManualAction(input.Transition, inputs, input.Comment, input.Reason);
        return RunAsync(taskId, subject, (context, work, actor) => CaseEngine.Complete(context, work, taskId, actor, action), cancellationToken);
    }

    /// <summary>The holder hands the task to another person, who holds it from then on.</summary>
    public Task<Result<TaskDto>> DelegateAsync(Guid taskId, Guid subject, Guid to, string? comment, CancellationToken cancellationToken) =>
        RunAsync(taskId, subject, (context, work, actor) => CaseEngine.Delegate(context, work, taskId, actor, to, comment), cancellationToken);

    /// <summary>An administrator gives the task to a person, or back to its candidates when no person is named.</summary>
    public Task<Result<TaskDto>> ReassignAsync(Guid taskId, Guid administrator, Guid? to, string? reason, CancellationToken cancellationToken) =>
        RunAsync(taskId, administrator, (context, work, actor) => CaseEngine.Reassign(context, work, taskId, actor, to, reason), cancellationToken);

    private async Task<Result<TaskDto>> RunAsync(Guid taskId, Guid subject, Func<EngineContext, CaseWork, Actor, Result> command, CancellationToken cancellationToken)
    {
        if (await store.CaseIdOfTaskAsync(taskId, cancellationToken) is not { } caseId)
        {
            return WorkflowErrors.Task.NotFound;
        }

        var actor = await runner.ActorAsync(subject, cancellationToken);
        var result = await runner.RunAsync(caseId, null, actor, (context, work) => command(context, work, actor), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<TaskDto>([.. result.Errors]);
        }

        var (done, engine) = result.Value;
        var task = done.Tasks.First(candidate => candidate.Id == taskId);
        return TaskDto.Of(task, CaseService.MayWork(task, actor) ? [.. CaseEngine.Offered(engine, done, actor, onTask: true).Select(ActionDto.Of)] : []);
    }
}

/// <summary>The answers of client systems to the jobs the engine gave them.</summary>
public sealed class JobService(IWorkflowStore store, CaseRunner runner)
{
    public async Task<Result> CompleteAsync(Guid jobId, string? resultJson, string? client, CancellationToken cancellationToken)
    {
        DataValue? result = DataValue.Null;
        if (!string.IsNullOrWhiteSpace(resultJson) && !DataValue.TryParse(resultJson, out result))
        {
            return Result.Failure(WorkflowErrors.Job.ResultInvalid);
        }

        return await RunAsync(jobId, client, (context, work) => CaseEngine.CompleteJob(context, work, jobId, result), cancellationToken);
    }

    public Task<Result> FailAsync(Guid jobId, string errorCode, string? message, string? client, CancellationToken cancellationToken) =>
        RunAsync(jobId, client, (context, work) => CaseEngine.FailJob(context, work, jobId, errorCode, message), cancellationToken);

    private async Task<Result> RunAsync(Guid jobId, string? client, Func<EngineContext, CaseWork, Result> command, CancellationToken cancellationToken) =>
        await store.CaseIdOfJobAsync(jobId, cancellationToken) is { } caseId
            ? await runner.RunAsync(caseId, client, null, command, cancellationToken)
            : Result.Failure(WorkflowErrors.Job.NotFound);
}

/// <summary>The people directory: who is in which group and who manages whom, as the client systems say.</summary>
public sealed class DirectoryService(IWorkflowStore store, CaseRunner runner)
{
    public async Task<Result> UpsertAsync(PersonRecord person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        if (!DefinitionFormats.IsClientCode(person.Source))
        {
            return Result.Failure(WorkflowErrors.Client.Unknown);
        }

        if (person.Groups.Any(group => !DefinitionFormats.IsCode(group.Code)) || person.Managers.Any(manager => !DefinitionFormats.IsCode(manager.Relation) && !DefinitionFormats.IsWord(manager.Relation)))
        {
            return Result.Failure(WorkflowErrors.Person.NotFound with { Type = ErrorType.Validation, Message = "A group code or a relation is not valid." });
        }

        await store.ReplacePersonAsync(person, runner.Now, cancellationToken);
        await runner.SaveAsync(cancellationToken);
        return Result.Success();
    }
}
