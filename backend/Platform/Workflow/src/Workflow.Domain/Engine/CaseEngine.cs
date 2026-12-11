using System.Globalization;
using BB.Domain;
using Workflow.Domain.Cases;
using Workflow.Domain.Data;
using Workflow.Domain.Definitions;
using Workflow.Domain.Definitions.Graph;
using Workflow.Domain.Definitions.Model;
using Workflow.Domain.Rules;

namespace Workflow.Domain.Engine;

/// <summary>
/// The case engine: every change to a case goes through one of these commands. Pure — it changes the objects it is
/// given and reports history lines and facts; saving them in one transaction is the caller's part. A command that
/// fails must not be saved.
/// </summary>
public static class CaseEngine
{
    public static Result<CaseWork> Start(EngineContext context, StartRequest request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);
        var definition = context.Definition;
        var access = definition.Document.Access;
        if (request.Starter is null && definition.UsesStarter)
        {
            return WorkflowErrors.Case.StarterRequired;
        }

        if (context.Client is { } client && access?.Clients is { } clients && !clients.Contains(client))
        {
            return WorkflowErrors.Client.NotOwner;
        }

        var problems = VariableRules.Check(definition.Document.Variables, request.Variables, whole: true);
        if (problems.Count > 0)
        {
            return Result.Failure<CaseWork>([.. problems.Select(key => WorkflowErrors.Case.VariablesInvalid with { Field = key })]);
        }

        var @case = new WorkflowCase
        {
            Id = Guid.NewGuid(),
            DefinitionId = context.DefinitionId,
            DefinitionKey = definition.Key,
            DefinitionVersion = context.DefinitionVersion,
            Owner = definition.Owner,
            BusinessKey = request.BusinessKey,
            OpenSlot = request.BusinessKey is null ? null : $"{definition.Key}|{request.Scope}|{request.BusinessKey}",
            Scope = request.Scope,
            Status = CaseStatus.Running,
            Step = definition.Start.Code,
            StepVisit = 1,
            StepEnteredAt = context.Now,
            Priority = 5,
            Data = new DataMap(request.Variables).ToJson(),
            StartedBy = request.Starter?.Id,
            StartedByClient = context.Client,
            StartedAt = context.Now,
        };
        @case.RootCaseId = @case.Id;
        var work = new CaseWork(@case, [], []) { IsNew = true };
        foreach (var kept in request.Kept)
        {
            work.Adopt(kept);
        }

        var run = new Run(context, work, request.Starter);
        if (access?.Start is { } rule && request.Starter is { } starter && !run.Matches(rule, starter))
        {
            return WorkflowErrors.Case.StartNotPermitted;
        }

        var result = run.Guarded(() =>
        {
            run.Line(HistoryKind.CaseOpened, line => line.ToStep = @case.Step);
            run.Tell(FactKind.CaseStarted, fact => fact with { ToStep = @case.Step });
            run.Enter(definition.Start);
            run.Advance();
            return Result.Success();
        });
        return result.IsSuccess ? work : Result.Failure<CaseWork>([.. result.Errors]);
    }

    /// <summary>A candidate takes a Ready task.</summary>
    public static Result Claim(EngineContext context, CaseWork work, Guid taskId, Actor actor) =>
        new Run(context, work, actor).Guarded(run =>
        {
            var task = run.TaskOf(taskId);
            if (task is null)
            {
                return WorkflowErrors.Task.NotFound;
            }

            if (!task.IsOpen)
            {
                return WorkflowErrors.Task.Closed;
            }

            if (task.Assignee is { } holder)
            {
                return holder == actor.Id ? Result.Success() : WorkflowErrors.Task.ClaimedByOther;
            }

            if (!Run.IsCandidate(task, actor))
            {
                return WorkflowErrors.Task.NotCandidate;
            }

            run.Assign(task, actor.Id, HistoryKind.TaskClaimed, "Claimed");
            return Result.Success();
        });

    /// <summary>The holder gives a task back to its candidates.</summary>
    public static Result Release(EngineContext context, CaseWork work, Guid taskId, Actor actor) =>
        new Run(context, work, actor).Guarded(run =>
        {
            var task = run.TaskOf(taskId);
            if (task is null)
            {
                return WorkflowErrors.Task.NotFound;
            }

            if (!task.IsOpen)
            {
                return WorkflowErrors.Task.Closed;
            }

            if (task.Assignee != actor.Id)
            {
                return WorkflowErrors.Task.NotHolder;
            }

            task.Status = WorkTaskStatus.Ready;
            task.Assignee = null;
            task.AssignedAt = null;
            task.Version++;
            run.Line(HistoryKind.TaskReleased, line =>
            {
                line.TaskId = task.Id;
                line.Subject = actor.Id;
            });
            run.Tell(FactKind.TaskReleased, fact => fact with { Task = task, Subject = actor.Id, Cause = "Released" });
            return Result.Success();
        });

    /// <summary>The holder hands a task to another person, who holds it from then on.</summary>
    public static Result Delegate(EngineContext context, CaseWork work, Guid taskId, Actor actor, Guid to, string? comment) =>
        new Run(context, work, actor).Guarded(run =>
        {
            var task = run.TaskOf(taskId);
            if (task is null)
            {
                return WorkflowErrors.Task.NotFound;
            }

            if (!task.IsOpen)
            {
                return WorkflowErrors.Task.Closed;
            }

            if (task.Assignee != actor.Id)
            {
                return WorkflowErrors.Task.NotHolder;
            }

            if (to == actor.Id || run.Barred(to))
            {
                return WorkflowErrors.Task.NotCandidate;
            }

            task.DelegatedBy = actor.Id;
            run.Hand(task, to, HistoryKind.TaskDelegated, "Delegated", comment);
            return Result.Success();
        });

    /// <summary>
    /// An administrator gives a task to a person, or back to its candidates when no person is named. A reason is
    /// required; whether the caller is an administrator is decided before the engine is called.
    /// </summary>
    public static Result Reassign(EngineContext context, CaseWork work, Guid taskId, Actor administrator, Guid? to, string? reason) =>
        new Run(context, work, administrator).Guarded(run =>
        {
            var task = run.TaskOf(taskId);
            if (task is null)
            {
                return WorkflowErrors.Task.NotFound;
            }

            if (!task.IsOpen)
            {
                return WorkflowErrors.Task.Closed;
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return WorkflowErrors.Action.InputsInvalid with { Field = "reason" };
            }

            if (to is { } person)
            {
                if (run.Barred(person))
                {
                    return WorkflowErrors.Task.NotCandidate;
                }

                if (task.Assignee != person)
                {
                    task.DelegatedBy = null;
                    run.Hand(task, person, HistoryKind.TaskReassigned, "Reassigned", reason);
                }

                return Result.Success();
            }

            if (task.Assignee is { } previous)
            {
                task.Status = WorkTaskStatus.Ready;
                task.Assignee = null;
                task.AssignedAt = null;
                task.DelegatedBy = null;
                task.Version++;
                run.Line(HistoryKind.TaskReassigned, line =>
                {
                    line.TaskId = task.Id;
                    line.CommentText = reason;
                });
                run.Tell(FactKind.TaskReleased, fact => fact with { Task = task, Subject = previous, Cause = "Reassigned" });
            }

            return Result.Success();
        });

    /// <summary>A person completes a task with one of the step's manual transitions.</summary>
    public static Result Complete(EngineContext context, CaseWork work, Guid taskId, Actor actor, ManualAction action) =>
        new Run(context, work, actor).Guarded(run =>
        {
            var @case = work.Case;
            var task = run.TaskOf(taskId);
            if (task is null)
            {
                return WorkflowErrors.Task.NotFound;
            }

            if (!task.IsOpen)
            {
                return WorkflowErrors.Task.Closed;
            }

            if (!@case.IsOpen)
            {
                return WorkflowErrors.Case.Closed;
            }

            if (@case.Step != task.Step || @case.StepVisit != task.StepVisit)
            {
                return WorkflowErrors.Action.StepMoved;
            }

            if (task.Assignee is { } holder ? holder != actor.Id : task.HolderOnly)
            {
                return WorkflowErrors.Task.NotHolder;
            }

            if (task.Assignee is null && !Run.IsCandidate(task, actor))
            {
                return WorkflowErrors.Task.NotCandidate;
            }

            var transition = context.Definition.FindTransition(@case.Step, action.Transition);
            if (transition is not { IsTaskAction: true })
            {
                return WorkflowErrors.Action.NotOffered;
            }

            var refusal = run.Refusal(transition, actor, action);
            if (refusal is not null)
            {
                return refusal;
            }

            if (run.Voting() is { } multi)
            {
                return run.Vote(task, transition, multi, actor, action);
            }

            run.Take(action.Inputs);
            task.Status = WorkTaskStatus.Completed;
            task.Outcome = transition.Code;
            task.CompletedBy = actor.Id;
            task.CompletedAt = context.Now;
            task.Assignee ??= actor.Id;
            task.Version++;
            run.Tell(FactKind.TaskCompleted, fact => fact with { Task = task, Subject = actor.Id, Outcome = transition.Code });
            run.Remember(actor);
            run.Move(transition, task.Id, action);
            run.Advance();
            return Result.Success();
        });

    /// <summary>A person takes an action the current step offers on the case itself.</summary>
    public static Result Act(EngineContext context, CaseWork work, Actor actor, ManualAction action) =>
        new Run(context, work, actor).Guarded(run =>
        {
            if (!work.Case.IsOpen)
            {
                return WorkflowErrors.Case.Closed;
            }

            var transition = context.Definition.FindTransition(work.Case.Step, action.Transition);
            if (transition is { IsTaskAction: true })
            {
                return WorkflowErrors.Action.TaskRequired;
            }

            if (transition is not { IsCaseAction: true })
            {
                return WorkflowErrors.Action.NotOffered;
            }

            var refusal = run.Refusal(transition, actor, action);
            if (refusal is not null)
            {
                return refusal;
            }

            run.Take(action.Inputs);
            run.Remember(actor);
            run.Move(transition, null, action);
            run.Advance();
            return Result.Success();
        });

    /// <summary>Changes variables from outside; the conditions of the current step are evaluated again.</summary>
    public static Result SetVariables(EngineContext context, CaseWork work, OrderedMap<DataValue> values, Actor? actor) =>
        new Run(context, work, actor).Guarded(run =>
        {
            if (!work.Case.IsOpen)
            {
                return WorkflowErrors.Case.Closed;
            }

            var problems = VariableRules.Check(context.Definition.Document.Variables, values, whole: false);
            if (problems.Count > 0)
            {
                return Result.Failure([.. problems.Select(key => WorkflowErrors.Case.VariablesInvalid with { Field = key })]);
            }

            run.Take(values);
            run.Line(HistoryKind.VariablesChanged, line => line.Inputs = run.Masked(values));
            run.Advance();
            return Result.Success();
        });

    /// <summary>Stops the case: its open tasks and jobs are cancelled and it never moves again.</summary>
    public static Result Cancel(EngineContext context, CaseWork work, string reason, Actor? actor) =>
        new Run(context, work, actor).Guarded(run =>
        {
            if (!work.Case.IsOpen)
            {
                return WorkflowErrors.Case.Closed;
            }

            if (!work.Case.IsRoot)
            {
                return WorkflowErrors.Case.NotRoot;
            }

            run.CancelBy(reason);
            return Result.Success();
        });

    /// <summary>A client system reports the result of a job; the case leaves the job step.</summary>
    public static Result CompleteJob(EngineContext context, CaseWork work, Guid jobId, DataValue result) =>
        new Run(context, work, null).Guarded(run =>
        {
            var job = work.Jobs.FirstOrDefault(candidate => candidate.Id == jobId);
            if (job is null)
            {
                return WorkflowErrors.Job.NotFound;
            }

            if (!job.IsOpen)
            {
                return WorkflowErrors.Job.StaleAttempt;
            }

            var step = context.Definition.StepOf(job.Step);
            if (step.Job?.ResultInto is { } variable)
            {
                run.Set(variable, result);
            }

            job.Status = WorkJobStatus.Completed;
            job.Result = result.ToJson();
            job.CompletedAt = context.Now;
            job.Version++;
            var transition = context.Definition.ExitsOf(job.Step)
                .FirstOrDefault(exit => exit.Trigger == TransitionTrigger.JobCompleted && RuleEvaluator.Holds(exit.Condition, run.Scope(result)));
            if (transition is null)
            {
                throw new EngineDataException($"No 'jobCompleted' transition of step '{job.Step}' holds.");
            }

            run.Move(transition, null, null);
            run.Advance();
            return Result.Success();
        });

    /// <summary>A client system reports that a job failed for good; the case takes the matching 'jobFailed' transition.</summary>
    public static Result FailJob(EngineContext context, CaseWork work, Guid jobId, string errorCode, string? message) =>
        new Run(context, work, null).Guarded(run =>
        {
            var job = work.Jobs.FirstOrDefault(candidate => candidate.Id == jobId);
            if (job is null)
            {
                return WorkflowErrors.Job.NotFound;
            }

            if (!job.IsOpen)
            {
                return WorkflowErrors.Job.StaleAttempt;
            }

            job.Status = WorkJobStatus.Failed;
            job.ErrorCode = errorCode;
            job.LastError = message;
            job.CompletedAt = context.Now;
            job.Version++;
            run.Line(HistoryKind.JobAttemptFailed, line =>
            {
                line.RefId = job.Id;
                line.Details = DataValue.MapOf(("attempt", job.Attempt), ("errorCode", errorCode)).ToJson();
            });
            var failed = context.Definition.ExitsOf(job.Step).Where(exit => exit.Trigger == TransitionTrigger.JobFailed).ToList();
            var transition = failed.FirstOrDefault(exit => exit.ErrorCode == errorCode) ?? failed.FirstOrDefault(exit => exit.ErrorCode is null);
            if (transition is not null)
            {
                run.Move(transition, null, null);
                run.Advance();
            }

            return Result.Success();
        });

    /// <summary>
    /// A due timer fires: its transition is taken, or its task is marked overdue. A timer of a step visit the case has
    /// left is cancelled instead; one that is not pending or not due yet is left alone.
    /// </summary>
    public static Result FireTimer(EngineContext context, CaseWork work, Guid timerId)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(work);
        var timer = work.Timers.FirstOrDefault(candidate => candidate.Id == timerId);
        if (timer is null || !timer.IsPending || timer.DueAt > context.Now)
        {
            return Result.Success();
        }

        return new Run(context, work, null).Guarded(run =>
        {
            timer.Version++;
            var task = timer.TaskId is { } taskId ? run.TaskOf(taskId) : null;
            if (!work.Case.IsOpen || timer.StepVisit != work.Case.StepVisit || ((timer.Kind is TimerKind.TaskDue or TimerKind.Escalation) && task is not { IsOpen: true }))
            {
                timer.Status = TimerStatus.Cancelled;
                return Result.Success();
            }

            timer.Status = TimerStatus.Fired;
            if (timer.Kind == TimerKind.Escalation && task is not null)
            {
                return run.Escalate(task, timer);
            }

            if (timer.Kind == TimerKind.TaskDue)
            {
                run.Line(HistoryKind.TaskOverdue, line =>
                {
                    line.TaskId = timer.TaskId;
                    line.RefId = timer.Id;
                });
                run.Tell(FactKind.TaskOverdue, fact => fact with { Task = task });
                return Result.Success();
            }

            var transition = context.Definition.FindTransition(work.Case.Step, timer.Ref)
                ?? throw new EngineDataException($"Step '{work.Case.Step}' has no transition '{timer.Ref}'.");
            if (!RuleEvaluator.Holds(transition.Condition, run.Scope()))
            {
                run.Line(HistoryKind.TimerSkipped, line =>
                {
                    line.Transition = transition.Code;
                    line.RefId = timer.Id;
                });
                return Result.Success();
            }

            run.Move(transition, null, null);
            run.Advance();
            return Result.Success();
        });
    }

    /// <summary>
    /// A message arrives for an open case. A step that waits for it takes its first message transition of that name
    /// whose condition holds. Otherwise the declaration decides: the message is kept for a later step, or refused.
    /// </summary>
    public static Result<DeliveryOutcome> Deliver(EngineContext context, CaseWork work, IncomingMessage message)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(message);
        var root = work.Root;
        if (!root.Case.IsOpen)
        {
            return WorkflowErrors.Case.Closed;
        }

        // Every open case of the tree reads the message from its own definition: the root first, then its children.
        var receivers = new List<(CaseWork Work, MessageDeclaration Declaration)>();
        Error[] problems = [WorkflowErrors.Message.Unknown];
        foreach (var member in root.Tree().Where(member => member.Case.IsOpen))
        {
            var found = Problems(context.Of(member.Case).Compiled, message, out var declared);
            if (declared is null)
            {
                continue;
            }

            if (found.Length > 0)
            {
                problems = found;
            }
            else
            {
                receivers.Add((member, declared));
            }
        }

        if (receivers.Count == 0)
        {
            return Result.Failure<DeliveryOutcome>(problems);
        }

        var declaration = receivers[0].Declaration;
        var outcome = DeliveryOutcome.Applied;
        var result = new Run(context, root, null).Guarded(run =>
        {
            var taken = false;
            foreach (var (member, _) in receivers)
            {
                var receiver = run.For(member);
                if (member.Case.IsOpen && receiver.Receive(message.Name, message.MessageId, message.Payload, null))
                {
                    receiver.Advance();
                    taken = true;
                }
            }

            if (taken)
            {
                return Result.Success();
            }

            if (declaration.EffectiveWhenNotAwaited == WhenNotAwaited.Refuse)
            {
                return WorkflowErrors.Message.NotAwaited;
            }

            run.Keep(message, declaration);
            outcome = DeliveryOutcome.Kept;
            return Result.Success();
        });
        return result.IsSuccess ? outcome : Result.Failure<DeliveryOutcome>([.. result.Errors]);
    }

    /// <summary>
    /// Messages kept for the business key while no case existed come under the open case, and its step is offered them.
    /// </summary>
    public static Result Adopt(EngineContext context, CaseWork work, IReadOnlyList<KeptMessage> kept) =>
        new Run(context, work, null).Guarded(run =>
        {
            ArgumentNullException.ThrowIfNull(kept);
            if (!work.Case.IsOpen)
            {
                return WorkflowErrors.Case.Closed;
            }

            foreach (var message in kept)
            {
                work.Adopt(message);
            }

            run.OfferKept();
            run.Advance();
            return Result.Success();
        });

    /// <summary>
    /// A message whose declaration has `starts` opens a case: the variables of the case are read from its payload.
    /// </summary>
    public static Result<CaseWork> StartByMessage(EngineContext context, IncomingMessage message, StartRequest request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(request);
        var problems = Problems(context.Definition, message, out var declaration);
        if (problems.Length > 0 || declaration is null)
        {
            return Result.Failure<CaseWork>(problems);
        }

        if (declaration.Starts is not { } starts)
        {
            return WorkflowErrors.Message.NotAwaited;
        }

        var scope = new RuleScope
        {
            Vars = OrderedMap<DataValue>.Empty,
            Now = context.Now,
            Message = message.Payload,
            Case = DataValue.MapOf(
                ("businessKey", request.BusinessKey is null ? DataValue.Null : DataValue.Of(request.BusinessKey)),
                ("scope", request.Scope)),
        };
        var variables = starts.Variables.OrEmpty()
            .Select(entry => KeyValuePair.Create(entry.Key, RuleEvaluator.Resolve(entry.Value, scope)))
            .Where(entry => entry.Value is not DataNull)
            .ToOrderedMap();
        return Start(context, request with { Variables = variables });
    }

    /// <summary>Whether the definition declares the message and its payload fits the declaration.</summary>
    public static Error[] Problems(CompiledDefinition definition, IncomingMessage message, out MessageDeclaration? declaration)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(message);
        declaration = definition.FindMessage(message.Name);
        if (declaration is null)
        {
            return [WorkflowErrors.Message.Unknown];
        }

        return message.Payload.AsMap() is { } payload
            ? [.. VariableRules.Check(declaration.Payload, payload, whole: true).Select(key => WorkflowErrors.Message.PayloadInvalid with { Field = key })]
            : [WorkflowErrors.Message.PayloadInvalid];
    }

    /// <summary>The manual transitions of the current step this person may take now.</summary>
    public static IReadOnlyList<Transition> Offered(EngineContext context, CaseWork work, Actor actor, bool onTask)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(work);
        if (!work.Case.IsOpen)
        {
            return [];
        }

        var run = new Run(context, work, actor);
        return [.. context.Definition.ExitsOf(work.Case.Step)
            .Where(exit => (onTask ? exit.IsTaskAction : exit.IsCaseAction) && run.Permitted(exit, actor) && RuleEvaluator.Holds(exit.Condition, run.Scope()))];
    }

    private sealed class EngineDataException(string message) : Exception(message);

    /// <summary>What a command answers: success, or the errors that refuse it.</summary>
    private readonly struct Answer(Result result)
    {
        public Result Result { get; } = result;

        public static implicit operator Answer(Error error) => new(Result.Failure(error));

        public static implicit operator Answer(Result result) => new(result);
    }

    private sealed class Run
    {
        private readonly EngineContext _context;
        private readonly CompiledDefinition _definition;
        private readonly Dictionary<CaseWork, Run> _runs;
        private readonly CaseWork _work;
        private readonly Actor? _actor;
        private OrderedMap<DataValue> _vars;
        private OrderedMap<DataValue> _arrivals;
        private DataValue? _message;
        private bool _entering;

        public Run(EngineContext context, CaseWork work, Actor? actor)
            : this(context, work, actor, [])
        {
        }

        /// <summary>One run per case the command touches; they share the command, and are saved or dropped together.</summary>
        private Run(EngineContext context, CaseWork work, Actor? actor, Dictionary<CaseWork, Run> runs)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(work);
            _context = context;
            _work = work;
            _actor = actor;
            _definition = context.Of(work.Case).Compiled;
            _vars = DataValue.Parse(work.Case.Data).AsMap() ?? OrderedMap<DataValue>.Empty;
            _arrivals = DataValue.Parse(work.Case.Arrivals).AsMap() ?? OrderedMap<DataValue>.Empty;
            _runs = runs;
            _runs[work] = this;
        }

        /// <summary>The run of another case of the tree within the same command.</summary>
        public Run For(CaseWork work) => _runs.TryGetValue(work, out var run) ? run : new Run(_context, work, _actor, _runs);

        private WorkflowCase Case => _work.Case;

        public Result Guarded(Func<Run, Answer> command) => Guarded(() => command(this));

        public Result Guarded(Func<Answer> command)
        {
            try
            {
                var result = command().Result;
                if (result.IsSuccess)
                {
                    // Every case the command touched moves its row version: two commands that touch one case never both win.
                    foreach (var run in _runs.Values)
                    {
                        run.Case.Data = new DataMap(run._vars).ToJson();
                        run.Case.Arrivals = new DataMap(run._arrivals).ToJson();
                        run.Case.Version++;
                    }
                }

                return result;
            }
            catch (EngineDataException exception)
            {
                return Result.Failure(WorkflowErrors.Action.DataError with { Message = exception.Message });
            }
        }

        public RuleScope Scope(DataValue? job = null) => new()
        {
            Vars = _vars,
            Now = _context.Now,
            Job = job,
            Message = _message,
            Branches = _arrivals.Find("branches"),
            Calls = _arrivals.Find("calls"),
            Case = DataValue.MapOf(
                ("id", Case.Id.ToString("D")),
                ("businessKey", Case.BusinessKey is null ? DataValue.Null : DataValue.Of(Case.BusinessKey)),
                ("scope", Case.Scope),
                ("priority", Case.Priority),
                ("starter", Case.StartedBy is { } starter ? DataValue.Of(starter.ToString("D")) : DataValue.Null),
                ("startedAt", RuleEvaluator.Stamp(Case.StartedAt))),
            Actor = _actor is null
                ? null
                : DataValue.MapOf(
                    ("id", _actor.Id.ToString("D")),
                    ("kind", "user"),
                    ("groups", DataValue.ListOf(_actor.Groups.Order(StringComparer.Ordinal).Select(DataValue.Of)))),
        };

        public WorkTask? TaskOf(Guid id) => _work.Tasks.FirstOrDefault(task => task.Id == id);

        // ---- moving ---------------------------------------------------------------------------------------------

        /// <summary>Takes automatic transitions until none holds or the case closes.</summary>
        public void Advance()
        {
            for (var steps = 0; Case.IsOpen; steps++)
            {
                var scope = Scope();
                var next = _definition.ExitsOf(Case.Step)
                    .FirstOrDefault(exit => exit.Trigger == TransitionTrigger.Automatic && RuleEvaluator.Holds(exit.Condition, scope));
                if (next is null)
                {
                    return;
                }

                if (steps >= _context.MaxAutomaticSteps)
                {
                    throw new EngineDataException($"More than {_context.MaxAutomaticSteps} automatic steps in a row.");
                }

                Move(next, null, null);
            }
        }

        public void Move(Transition transition, Guid? taskId, ManualAction? action)
        {
            var from = _definition.StepOf(Case.Step);
            var to = _definition.StepOf(transition.To);
            Apply(from.OnExit);
            Apply(transition.Effects);
            CloseWork(transition.Trigger == TransitionTrigger.Joined ? "JoinFired" : "ParentMoved");
            Case.Participants = "{}";
            Case.PreviousStep = from.Code;
            Case.Step = to.Code;
            Case.StepVisit++;
            Case.StepEnteredAt = _context.Now;
            var trigger = DefinitionVocabulary.WordOf(transition.Trigger);
            Line(HistoryKind.StepChanged, line =>
            {
                line.Transition = transition.Code;
                line.FromStep = from.Code;
                line.ToStep = to.Code;
                line.TriggerKind = trigger;
                line.TaskId = taskId;
                line.CommentText = action?.Comment;
                line.ReasonCode = action?.Reason;
                line.Inputs = action is { Inputs.Count: > 0 } ? Masked(action.Inputs) : null;
            });
            Tell(FactKind.StepChanged, fact => fact with { FromStep = from.Code, ToStep = to.Code, Transition = transition.Code, Trigger = trigger });
            Enter(to);
        }

        public void Enter(Step step)
        {
            var visit = Case.StepVisit;
            Apply(step.OnEnter);
            switch (step.Kind)
            {
                case StepKind.End:
                    Case.Status = CaseStatus.Completed;
                    Case.Outcome = step.Outcome;
                    Case.ClosedAt = _context.Now;
                    Case.OpenSlot = null;
                    DropMessages();
                    Line(HistoryKind.CaseClosed, line => line.Details = DataValue.MapOf(("outcome", step.Outcome ?? string.Empty)).ToJson());
                    Tell(FactKind.CaseCompleted, fact => fact with { Outcome = step.Outcome });
                    CancelChildren("ParentClosed", detachedToo: true);
                    if (_work.Parent is { } parent)
                    {
                        For(parent).Arrive(this);
                    }

                    break;
                case StepKind.Task when step.Task is { } block:
                    CreateTask(step, block);
                    break;
                case StepKind.Job when step.Job is { } block:
                    CreateJob(step, block);
                    break;
                case StepKind.Fork:
                    Fork(step);
                    break;
                case StepKind.Call when step.Call is { } block:
                    Call(step, block);
                    break;
                default:
                    break;
            }

            if (!Case.IsOpen)
            {
                return;
            }

            // A timer transition without a wait of its own is the one an escalation entry moves the case by.
            foreach (var exit in _definition.ExitsOf(step.Code).Where(exit => exit.Trigger == TransitionTrigger.Timer && exit.Wait is not null))
            {
                var wait = Period(exit.Wait) ?? throw new EngineDataException($"Timer transition '{exit.Code}' has no wait.");
                AddTimer(TimerKind.Transition, exit.Code, null, _context.Now + wait);
            }

            OfferKept();

            // Children that ended while they were entered are counted by now: the join is checked once.
            if (Case.IsOpen && Case.StepVisit == visit && step.Kind is StepKind.Fork or StepKind.Call)
            {
                JoinCheck();
            }

            // Fewer voters than a count asks for: no vote can win, so the step is left at once.
            if (Case.IsOpen && Case.StepVisit == visit && step.Task?.Multi is { } multi)
            {
                Deadlock(step, multi);
            }
        }

        // ---- children ---------------------------------------------------------------------------------------------

        /// <summary>A fork opens one child per branch, on the definition of its parent, with a copy of the parent's data.</summary>
        private void Fork(Step step)
        {
            var branches = step.Branches.OrEmpty();
            var join = step.Join ?? Join.All;
            Case.JoinExpected = join.Kind switch
            {
                JoinKind.All => branches.Count,
                JoinKind.Any => 1,
                JoinKind.Count => join.Count ?? branches.Count,
                _ => 0,
            };
            Case.JoinArrived = 0;
            foreach (var branch in branches)
            {
                Report("branches", branch.Code, null);
            }

            var pinned = _context.Of(Case);
            var arrivals = new DataMap(_arrivals).ToJson();
            Begin([.. branches.Select(branch => Spawn(step, branch.Code, pinned, branch.Start, _vars, arrivals, join.Kind == JoinKind.None))]);
        }

        /// <summary>A call opens one child on another definition; the child holds only the input of the call.</summary>
        private void Call(Step step, CallBlock block)
        {
            var name = block.EffectiveVersion.Number is { } number ? $"{block.Definition}@{number}" : block.Definition;
            if (!_context.Callable.TryGetValue(name, out var pinned))
            {
                throw new EngineDataException($"Definition '{name}' has no published version to call.");
            }

            if (pinned.Compiled.UsesStarter && Case.StartedBy is null)
            {
                throw new EngineDataException($"Definition '{block.Definition}' needs a person as the starter of the case.");
            }

            var scope = Scope();
            var input = block.Input.OrEmpty()
                .Select(entry => KeyValuePair.Create(entry.Key, RuleEvaluator.Resolve(entry.Value, scope)))
                .Where(entry => entry.Value is not DataNull)
                .ToOrderedMap();
            var problems = VariableRules.Check(pinned.Compiled.Document.Variables, input, whole: true);
            if (problems.Count > 0)
            {
                throw new EngineDataException($"The input of call '{step.Code}' does not fit: {string.Join(", ", problems)}.");
            }

            Case.JoinExpected = 1;
            Case.JoinArrived = 0;
            Report("calls", step.Code, null);
            Begin([Spawn(step, null, pinned, pinned.Compiled.Start.Code, input, "{}", detached: false)]);
        }

        private Run Spawn(Step step, string? branch, PinnedDefinition pinned, string start, OrderedMap<DataValue> vars, string arrivals, bool detached)
        {
            if (Case.Depth >= _context.MaxDepth)
            {
                throw new EngineDataException($"A tree of cases is at most {_context.MaxDepth} levels deep.");
            }

            var child = new WorkflowCase
            {
                Id = Guid.NewGuid(),
                DefinitionId = pinned.Id,
                DefinitionKey = pinned.Compiled.Key,
                DefinitionVersion = pinned.Version,
                Owner = pinned.Compiled.Owner,
                BusinessKey = Case.BusinessKey,
                Scope = Case.Scope,
                Status = CaseStatus.Running,
                Step = start,
                StepVisit = 1,
                StepEnteredAt = _context.Now,
                Priority = Case.Priority,
                Data = new DataMap(vars).ToJson(),
                Arrivals = arrivals,
                StartedBy = Case.StartedBy,
                StartedByClient = Case.StartedByClient,
                StartedAt = _context.Now,
                RootCaseId = Case.RootCaseId,
                ParentCaseId = Case.Id,
                BranchCode = branch,
                ParentStep = step.Code,
                ParentStepVisit = Case.StepVisit,
                Detached = detached,
                Depth = Case.Depth + 1,
                TreeKey = Case.CommandKey,
            };
            var work = new CaseWork(child, [], []) { IsNew = true };
            _work.Attach(work);
            return For(work);
        }

        /// <summary>
        /// Enters the children in document order. One that ends at once is counted, and the join waits until all of
        /// them are entered.
        /// </summary>
        private void Begin(List<Run> children)
        {
            _entering = true;
            try
            {
                foreach (var child in children)
                {
                    child.Line(HistoryKind.CaseOpened, line => line.ToStep = child.Case.Step);
                    child.Tell(FactKind.CaseStarted, fact => fact with { ToStep = child.Case.Step });
                    child.Enter(child._definition.StepOf(child.Case.Step));
                    child.Advance();
                }
            }
            finally
            {
                _entering = false;
            }
        }

        /// <summary>A child ended: its outcome and declared outputs are written on the parent, then the join is checked.</summary>
        private void Arrive(Run child)
        {
            var arrived = child.Case;
            if (arrived.Detached || !Case.IsOpen || Case.Step != arrived.ParentStep || Case.StepVisit != arrived.ParentStepVisit)
            {
                child.Line(HistoryKind.ArrivalDiscarded, line => line.RefId = Case.Id);
                return;
            }

            var step = _definition.StepOf(Case.Step);
            var outputs = arrived.BranchCode is { } code
                ? step.Branches.OrEmpty().FirstOrDefault(branch => branch.Code == code)?.Outputs
                : step.Call?.Outputs;
            var report = OrderedMap<DataValue>.Empty.Set("outcome", DataValue.Of(arrived.Outcome ?? string.Empty));
            foreach (var key in outputs.OrEmpty())
            {
                if (child._vars.Find(key) is { } value and not DataNull)
                {
                    report = report.Set(key, value);
                }
            }

            var name = arrived.BranchCode ?? step.Code;
            Report(arrived.BranchCode is null ? "calls" : "branches", name, report);
            Case.JoinArrived++;
            Line(HistoryKind.ArrivalCounted, line =>
            {
                line.RefId = arrived.Id;
                line.Details = DataValue.MapOf(("child", name), ("outcome", arrived.Outcome ?? string.Empty)).ToJson();
            });
            if (!_entering && JoinCheck())
            {
                Advance();
            }
        }

        /// <summary>
        /// Takes the joined transition when enough children arrived, or when a branch ended with an outcome that ends
        /// the fork early. The children still open are cancelled by the move.
        /// </summary>
        private bool JoinCheck()
        {
            var step = _definition.StepOf(Case.Step);
            if (!Case.IsOpen || step.Kind is not (StepKind.Fork or StepKind.Call))
            {
                return false;
            }

            var early = step.EndEarlyOn.OrEmpty();
            var endsEarly = early.Count > 0 && step.Branches.OrEmpty().Any(branch =>
                _arrivals.Find("branches")?.Find(branch.Code, "outcome") is DataText outcome && early.Any(word => word == outcome.Value));
            if (Case.JoinArrived < Case.JoinExpected && !endsEarly)
            {
                return false;
            }

            var joined = _definition.ExitsOf(step.Code).FirstOrDefault(exit => exit.Trigger == TransitionTrigger.Joined)
                ?? throw new EngineDataException($"Step '{step.Code}' has no 'joined' transition.");
            Move(joined, null, null);
            return true;
        }

        /// <summary>Writes, or clears, what one child reported under `branches` or `calls`.</summary>
        private void Report(string root, string name, OrderedMap<DataValue>? report)
        {
            var reports = _arrivals.Find(root)?.AsMap() ?? OrderedMap<DataValue>.Empty;
            reports = report is null
                ? reports.Where(entry => entry.Key != name).ToOrderedMap()
                : reports.Set(name, new DataMap(report));
            _arrivals = _arrivals.Set(root, new DataMap(reports));
        }

        private void CancelChildren(string reason, bool detachedToo)
        {
            foreach (var child in _work.Children.Where(child => child.Case.IsOpen && (detachedToo || !child.Case.Detached)).ToList())
            {
                For(child).CancelBy(reason);
            }
        }

        /// <summary>Stops the case and everything under it. A case stopped from above reports nothing to its parent.</summary>
        public void CancelBy(string reason)
        {
            CloseWork(reason);
            CancelChildren(reason, detachedToo: true);
            DropMessages();
            Case.Status = CaseStatus.Cancelled;
            Case.ClosedAt = _context.Now;
            Case.OpenSlot = null;
            Line(HistoryKind.CaseCancelled, line => line.CommentText = reason);
            Tell(FactKind.CaseCancelled, fact => fact with { Reason = reason });
        }

        private void AddTimer(TimerKind kind, string reference, Guid? taskId, DateTime dueAt) =>
            _work.Add(new WorkTimer
            {
                Id = Guid.NewGuid(),
                CaseId = Case.Id,
                TaskId = taskId,
                Kind = kind,
                Ref = reference,
                StepVisit = Case.StepVisit,
                DueAt = dueAt,
                Status = TimerStatus.Pending,
                CreatedAt = _context.Now,
            });

        // ---- messages ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The case takes its first message transition of this name whose condition holds; false when the step does
        /// not wait for the message. While the transition is taken, `message.*` reads the payload.
        /// </summary>
        public bool Receive(string name, Guid messageId, DataValue payload, KeptMessage? kept)
        {
            var previous = _message;
            _message = payload;
            try
            {
                var scope = Scope();
                var transition = _definition.ExitsOf(Case.Step)
                    .FirstOrDefault(exit => exit.Trigger == TransitionTrigger.Message && exit.Message == name && RuleEvaluator.Holds(exit.Condition, scope));
                if (transition is null)
                {
                    return false;
                }

                if (kept is not null)
                {
                    _work.Root.Remove(kept);
                }

                Line(HistoryKind.MessageApplied, line =>
                {
                    line.Transition = transition.Code;
                    line.RefId = messageId;
                    line.Details = DataValue.MapOf(("name", name)).ToJson();
                });
                Move(transition, null, null);
                return true;
            }
            finally
            {
                _message = previous;
            }
        }

        public void Keep(IncomingMessage message, MessageDeclaration declaration)
        {
            _work.Add(new KeptMessage
            {
                Id = Guid.NewGuid(),
                MessageId = message.MessageId,
                Name = message.Name,
                CaseId = Case.Id,
                DefinitionKey = Case.DefinitionKey,
                Scope = Case.Scope,
                BusinessKey = Case.BusinessKey,
                Payload = message.Payload.ToJson(),
                ReceivedAt = _context.Now,
                ExpiresAt = _context.Now + (Period(declaration.KeepFor) ?? _context.KeepMessagesFor),
            });
            Line(HistoryKind.MessageKept, line =>
            {
                line.RefId = message.MessageId;
                line.Details = DataValue.MapOf(("name", message.Name)).ToJson();
            });
        }

        /// <summary>Offers the kept messages to the current step, oldest first; an expired one is dropped.</summary>
        public void OfferKept()
        {
            // The root keeps the messages of the whole tree; any of its cases may be the one that waits for one.
            var holder = _work.Root;
            foreach (var kept in holder.Messages.OrderBy(message => message.ReceivedAt).ToList())
            {
                if (!Case.IsOpen)
                {
                    return;
                }

                if (kept.ExpiresAt <= _context.Now)
                {
                    holder.Remove(kept);
                }
                else if (Receive(kept.Name, kept.MessageId, DataValue.Parse(kept.Payload), kept))
                {
                    // The case moved; the step it entered was offered the rest.
                    return;
                }
            }
        }

        /// <summary>A closed case keeps no message.</summary>
        public void DropMessages()
        {
            foreach (var kept in _work.Messages.ToList())
            {
                _work.Remove(kept);
            }
        }

        /// <summary>Cancels the open tasks, jobs and timers of the case: the step that made them is being left.</summary>
        public void CloseWork(string childReason = "ParentMoved")
        {
            CancelChildren(childReason, detachedToo: false);
            foreach (var timer in _work.Timers.Where(timer => timer.IsPending))
            {
                timer.Status = TimerStatus.Cancelled;
                timer.Version++;
            }

            foreach (var task in _work.Tasks.Where(task => task.IsOpen))
            {
                task.Status = WorkTaskStatus.Cancelled;
                task.Version++;
                Tell(FactKind.TaskCancelled, fact => fact with { Task = task });
            }

            foreach (var job in _work.Jobs.Where(job => job.IsOpen))
            {
                job.Status = WorkJobStatus.Cancelled;
                job.Version++;
                Tell(FactKind.JobCancelled, fact => fact with { Job = job });
            }
        }

        private void CreateTask(Step step, TaskBlock block)
        {
            if (block.Multi is { } multi && block.Actors is { } voters && People(voters) is { Count: > 0 } people)
            {
                // One task per voter, held by that person. A sequential step gives out one task at a time.
                var issued = multi.Mode == MultiMode.Sequential ? 1 : people.Count;
                SaveBallot(people, issued, OrderedMap<DataValue>.Empty);
                foreach (var person in people.Take(issued))
                {
                    Assign(AddTask(step, block, [(CandidateKind.User, person.ToString("D"))]), person, HistoryKind.TaskAllocated, "Allocated");
                }

                return;
            }

            // One task. A multi-person step whose rule names nobody falls back to it too: completing it is no vote.
            var queue = _definition.FindQueue(block.Queue);
            var candidates = Candidates(block.Actors ?? queue?.Audience);
            if (candidates.Count == 0)
            {
                candidates = Candidates(block.Fallback);
            }

            var task = AddTask(step, block, candidates);
            Guid? holder = block.Assignment switch
            {
                TaskAssignment.Starter => Case.StartedBy,
                TaskAssignment.Direct when candidates is [(CandidateKind.User, var only)] => Guid.Parse(only),
                _ => null,
            };
            if (holder is { } single)
            {
                Assign(task, single, HistoryKind.TaskAllocated, "Allocated");
            }
        }

        /// <summary>One task of the step with its candidates, its due time and the timers of its escalation chain.</summary>
        private WorkTask AddTask(Step step, TaskBlock block, List<(CandidateKind Kind, string Value)> candidates)
        {
            var task = new WorkTask
            {
                Id = Guid.NewGuid(),
                CaseId = Case.Id,
                DefinitionKey = Case.DefinitionKey,
                Step = step.Code,
                StepVisit = Case.StepVisit,
                TitleEn = Render(block.Title.En),
                TitleAr = Render(block.Title.Ar),
                QueueCode = block.Queue,
                Status = WorkTaskStatus.Ready,
                HolderOnly = block.EffectiveHolderOnly,
                DueAt = Due(block),
                Priority = Case.Priority,
                CreatedAt = _context.Now,
            };
            foreach (var (kind, value) in candidates)
            {
                task.Candidates.Add(new TaskCandidate { Kind = kind, Value = value });
            }

            _work.Add(task);
            Tell(FactKind.TaskCreated, fact => fact with { Task = task });
            if (task.DueAt is { } due)
            {
                AddTimer(TimerKind.TaskDue, task.Id.ToString("D"), task.Id, due);
                var chain = block.Escalation.OrEmpty();
                for (var entry = 0; entry < chain.Count; entry++)
                {
                    AddTimer(TimerKind.Escalation, entry.ToString(CultureInfo.InvariantCulture), task.Id, due + Offset(chain[entry].After));
                }
            }

            return task;
        }

        /// <summary>An escalation entry's distance from the due time: zero, or negative for a reminder before the task is due.</summary>
        private TimeSpan Offset(DurationSpec spec) => spec switch
        {
            LiteralDuration literal => literal.Period.Total,
            ReferenceDuration reference when RuleEvaluator.Read(reference.Path, Scope()) is DataText text && IsoPeriod.TryParse(text.Value, out var period) => period.Total,
            _ => throw new EngineDataException("The 'after' of an escalation entry is not a duration."),
        };

        public void Assign(WorkTask task, Guid person, HistoryKind kind, string cause)
        {
            task.Status = WorkTaskStatus.Reserved;
            task.Assignee = person;
            task.AssignedAt = _context.Now;
            task.Version++;
            Line(kind, line =>
            {
                line.TaskId = task.Id;
                line.Subject = person;
            });
            Tell(FactKind.TaskAssigned, fact => fact with { Task = task, Subject = person, Cause = cause });
        }

        private void CreateJob(Step step, JobBlock block)
        {
            var scope = Scope();
            var input = block.Input.OrEmpty()
                .Select(entry => KeyValuePair.Create(entry.Key, RuleEvaluator.Resolve(entry.Value, scope)))
                .ToOrderedMap();
            var job = new WorkJob
            {
                Id = Guid.NewGuid(),
                CaseId = Case.Id,
                Step = step.Code,
                StepVisit = Case.StepVisit,
                JobType = block.Type,
                Input = new DataMap(input).ToJson(),
                Status = WorkJobStatus.Ready,
                Attempt = 1,
                DeadlineAt = _context.Now + (Period(block.Timeout) ?? _context.JobTimeout),
                CreatedAt = _context.Now,
            };
            _work.Add(job);
            Tell(FactKind.JobCreated, fact => fact with { Job = job });
        }

        private DateTime? Due(TaskBlock block) =>
            Period(block.Sla) is { } period
                ? (block.EffectiveSlaFrom == SlaFrom.CaseStart ? Case.StartedAt : _context.Now) + period
                : null;

        /// <summary>A duration in calendar time; a setting is not resolved by this build and gives none.</summary>
        private TimeSpan? Period(DurationSpec? spec)
        {
            switch (spec)
            {
                case LiteralDuration literal:
                    return literal.Period.Total;
                case ReferenceDuration reference:
                    if (RuleEvaluator.Read(reference.Path, Scope()) is DataText text && IsoPeriod.TryParse(text.Value, out var period) && !period.IsNegative && !period.IsZero)
                    {
                        return period.Total;
                    }

                    throw new EngineDataException($"'{reference.Path}' is not a duration.");
                default:
                    return null;
            }
        }

        private string Render(string text)
        {
            if (!TitleTemplate.TryParse(text, out var template))
            {
                return text;
            }

            var scope = Scope();
            return string.Concat(template.Parts.Select(part => part switch
            {
                TitleText plain => plain.Text,
                TitlePlaceholder placeholder => RuleEvaluator.Read(placeholder.Path, scope) switch
                {
                    DataText value => value.Value,
                    null => string.Empty,
                    var other => other.ToJson(),
                },
                _ => string.Empty,
            }));
        }

        // ---- data -----------------------------------------------------------------------------------------------

        public void Set(string key, DataValue value)
        {
            var declaration = _definition.FindVariable(key);
            if (declaration is null || !VariableRules.Fits(declaration, value))
            {
                throw new EngineDataException($"The value for variable '{key}' does not fit its declaration.");
            }

            _vars = _vars.Set(key, value);
        }

        public void Take(OrderedMap<DataValue> values)
        {
            foreach (var entry in values)
            {
                Set(entry.Key, entry.Value);
            }
        }

        /// <summary>The inputs as JSON for history, with the values of sensitive variables hidden.</summary>
        public string Masked(OrderedMap<DataValue> values) =>
            new DataMap(values
                .Select(entry => KeyValuePair.Create(entry.Key, _definition.FindVariable(entry.Key) is { EffectiveSensitive: true } ? DataValue.Of("***") : entry.Value))
                .ToOrderedMap()).ToJson();

        private void Apply(ValueList<Effect>? effects)
        {
            foreach (var effect in effects.OrEmpty())
            {
                var scope = Scope();
                switch (effect)
                {
                    case SetVariablesEffect set:
                        foreach (var entry in set.Set)
                        {
                            Set(entry.Key, RuleEvaluator.Resolve(entry.Value, scope));
                        }

                        break;
                    case IncrementEffect increment:
                        var current = _vars.Find(increment.Variable) switch
                        {
                            DataNumber number => number.Value,
                            null or DataNull => 0m,
                            _ => throw new EngineDataException($"Variable '{increment.Variable}' is not a number."),
                        };
                        Set(increment.Variable, DataValue.Of(current + increment.EffectiveBy));
                        break;
                    case DecideEffect decide:
                        var table = _definition.FindDecision(decide.Decision)
                            ?? throw new EngineDataException($"Decision '{decide.Decision}' is not declared.");
                        Set(decide.Into, new DataMap(RuleEvaluator.Decide(table, scope)));
                        break;
                    case SetPriorityEffect priority:
                        Case.Priority = RuleEvaluator.Resolve(priority.Value, scope) is DataNumber level
                            ? (int)Math.Clamp(level.Value, 1m, 9m)
                            : throw new EngineDataException("A priority is a number.");
                        break;
                    case RaiseSignalEffect signal:
                        var payload = signal.Payload
                            .Select(entry => KeyValuePair.Create(entry.Key, RuleEvaluator.Resolve(entry.Value, scope)))
                            .ToOrderedMap();
                        Tell(FactKind.SignalRaised, fact => fact with { SignalType = signal.Type, PayloadJson = new DataMap(payload).ToJson() });
                        break;
                    default:
                        // A 'notify' effect is not sent by this version of the engine.
                        break;
                }
            }
        }

        // ---- people ---------------------------------------------------------------------------------------------

        // ---- votes ----------------------------------------------------------------------------------------------

        /// <summary>The voters of this visit in order, how many of them got their task, and the votes per transition.</summary>
        private (List<Guid> People, int Issued, OrderedMap<DataValue> Votes) Ballot()
        {
            var stored = DataValue.Parse(Case.Participants);
            List<Guid> people = [.. (stored.Find("people")?.AsList()).OrEmpty().OfType<DataText>().Select(text => Guid.Parse(text.Value))];
            return (people, stored.Find("issued") is DataNumber issued ? (int)issued.Value : 0, stored.Find("votes")?.AsMap() ?? OrderedMap<DataValue>.Empty);
        }

        private void SaveBallot(List<Guid> people, int issued, OrderedMap<DataValue> votes) =>
            Case.Participants = DataValue.MapOf(
                ("people", DataValue.ListOf(people.Select(person => DataValue.Of(person.ToString("D"))))),
                ("issued", DataValue.Of((decimal)issued)),
                ("votes", new DataMap(votes))).ToJson();

        private static int Votes(OrderedMap<DataValue> votes, string code) => votes.Find(code) is DataNumber number ? (int)number.Value : 0;

        private static int Needed(CompletionRule rule, int voters) => rule.Kind switch
        {
            CompletionKind.Any => 1,
            CompletionKind.Count => rule.Count ?? 1,
            _ => voters,
        };

        /// <summary>The voting rule of the step, while the case stands at a multi-person step that has its voters.</summary>
        public MultiBlock? Voting() =>
            _definition.StepOf(Case.Step).Task?.Multi is { } multi && Ballot().People.Count > 0 ? multi : null;

        /// <summary>
        /// One person's vote: it closes that person's task. The vote that meets the rule of its transition moves the
        /// case and is the only one whose inputs change the variables; any other is recorded, and the step is left by
        /// its deadlock transition once no rule can be met any more.
        /// </summary>
        public Result Vote(WorkTask task, Transition transition, MultiBlock multi, Actor actor, ManualAction action)
        {
            var step = _definition.StepOf(Case.Step);
            var block = step.Task ?? throw new EngineDataException($"Step '{step.Code}' has no task.");
            var (people, issued, votes) = Ballot();
            task.Status = WorkTaskStatus.Completed;
            task.Outcome = transition.Code;
            task.CompletedBy = actor.Id;
            task.CompletedAt = _context.Now;
            task.Assignee ??= actor.Id;
            task.Inputs = action.Inputs.Count > 0 ? Masked(action.Inputs) : null;
            task.Version++;
            foreach (var timer in _work.Timers.Where(timer => timer.IsPending && timer.TaskId == task.Id))
            {
                timer.Status = TimerStatus.Cancelled;
                timer.Version++;
            }

            Tell(FactKind.TaskCompleted, fact => fact with { Task = task, Subject = actor.Id, Outcome = transition.Code });
            Remember(actor);
            votes = votes.Set(transition.Code, DataValue.Of((decimal)(Votes(votes, transition.Code) + 1)));
            SaveBallot(people, issued, votes);

            if (Votes(votes, transition.Code) >= Needed(multi.Completion.Find(transition.Code) ?? CompletionRule.Any, people.Count))
            {
                Take(action.Inputs);
                Move(transition, task.Id, action);
                Advance();
                return Result.Success();
            }

            Line(HistoryKind.VoteRecorded, line =>
            {
                line.Transition = transition.Code;
                line.TaskId = task.Id;
                line.Subject = actor.Id;
                line.CommentText = action.Comment;
                line.ReasonCode = action.Reason;
            });
            if (Deadlock(step, multi))
            {
                Advance();
            }
            else if (multi.Mode == MultiMode.Sequential && issued < people.Count)
            {
                var next = people[issued];
                SaveBallot(people, issued + 1, votes);
                Assign(AddTask(step, block, [(CandidateKind.User, next.ToString("D"))]), next, HistoryKind.TaskAllocated, "Allocated");
            }

            return Result.Success();
        }

        /// <summary>
        /// Leaves the step by its deadlock transition when no transition can still get the votes its rule asks for:
        /// the votes it has plus the people who have not voted are fewer than it needs.
        /// </summary>
        private bool Deadlock(Step step, MultiBlock multi)
        {
            var (people, _, votes) = Ballot();
            if (people.Count == 0)
            {
                return false;
            }

            var left = people.Count - multi.Completion.Sum(rule => Votes(votes, rule.Key));
            if (multi.Completion.Any(rule => Votes(votes, rule.Key) + left >= Needed(rule.Value, people.Count)))
            {
                return false;
            }

            var deadlock = _definition.ExitsOf(step.Code).FirstOrDefault(exit => exit.Trigger == TransitionTrigger.Deadlock)
                ?? throw new EngineDataException($"No vote of step '{step.Code}' can win any more, and the step has no 'deadlock' transition.");
            Move(deadlock, null, null);
            return true;
        }

        // ---- escalation, delegation ---------------------------------------------------------------------------------

        /// <summary>One entry of the escalation chain of a task fires: a notification, new candidates, or a move.</summary>
        public Result Escalate(WorkTask task, WorkTimer timer)
        {
            var step = _definition.StepOf(Case.Step);
            var chain = (step.Task?.Escalation).OrEmpty();
            if (!int.TryParse(timer.Ref, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= chain.Count)
            {
                throw new EngineDataException($"Step '{step.Code}' has no escalation entry '{timer.Ref}'.");
            }

            var entry = chain[index];
            var word = DefinitionVocabulary.WordOf(entry.Action);

            // An entry that reaches nobody, or whose move does not hold, is written down and does nothing.
            void Skipped() => Line(HistoryKind.TimerSkipped, line =>
            {
                line.TaskId = task.Id;
                line.RefId = timer.Id;
            });

            void Escalated()
            {
                Line(HistoryKind.TaskEscalated, line =>
                {
                    line.TaskId = task.Id;
                    line.RefId = timer.Id;
                    line.Details = DataValue.MapOf(("entry", DataValue.Of((decimal)index)), ("action", DataValue.Of(word))).ToJson();
                });
                Tell(FactKind.TaskEscalated, fact => fact with { Task = task, Entry = index, Action = word });
            }

            switch (entry.Action)
            {
                case EscalationAction.Notify:
                    var recipients = entry.To is { } to ? People(to, task) : [];
                    if (recipients.Count == 0 || entry.Template is not { } template)
                    {
                        Skipped();
                        break;
                    }

                    Escalated();
                    Tell(FactKind.NotificationRequested, fact => fact with { Task = task, Template = template, Recipients = recipients });
                    break;

                case EscalationAction.Reassign:
                    // The voters of the visit keep their own votes: none of them takes the task of another.
                    var voters = Ballot().People;
                    var candidates = Candidates(entry.To, task);
                    candidates.RemoveAll(candidate => candidate.Kind == CandidateKind.User && voters.Contains(Guid.Parse(candidate.Value)));
                    if (candidates.Count == 0)
                    {
                        Skipped();
                        break;
                    }

                    var previous = task.Assignee;
                    foreach (var gone in task.Candidates.Where(old => !candidates.Contains((old.Kind, old.Value))).ToList())
                    {
                        task.Candidates.Remove(gone);
                    }

                    foreach (var (kind, value) in candidates.Where(added => !task.Candidates.Any(old => old.Kind == added.Kind && old.Value == added.Value)).ToList())
                    {
                        task.Candidates.Add(new TaskCandidate { Kind = kind, Value = value });
                    }

                    task.Status = WorkTaskStatus.Ready;
                    task.Assignee = null;
                    task.AssignedAt = null;
                    task.DelegatedBy = null;
                    task.Version++;
                    Escalated();
                    if (candidates is [(CandidateKind.User, var only)])
                    {
                        Hand(task, Guid.Parse(only), HistoryKind.TaskReassigned, "Reassigned", null);
                    }
                    else
                    {
                        Line(HistoryKind.TaskReassigned, line => line.TaskId = task.Id);
                        if (previous is { } holder)
                        {
                            Tell(FactKind.TaskReleased, fact => fact with { Task = task, Subject = holder, Cause = "Reassigned" });
                        }
                    }

                    break;

                default:
                    var transition = (entry.Transition is { } code ? _definition.FindTransition(Case.Step, code) : null)
                        ?? throw new EngineDataException($"Step '{step.Code}' has no transition '{entry.Transition}' to escalate to.");
                    if (!RuleEvaluator.Holds(transition.Condition, Scope()))
                    {
                        Skipped();
                        break;
                    }

                    Escalated();
                    Move(transition, null, null);
                    Advance();
                    break;
            }

            return Result.Success();
        }

        /// <summary>
        /// A person a task of this step cannot be handed to: a voter of the visit, who has a vote of their own, or a
        /// person the step refuses every one of its task actions (the starter, an earlier actor).
        /// </summary>
        public bool Barred(Guid person)
        {
            if (Ballot().People.Contains(person))
            {
                return true;
            }

            var actions = _definition.ExitsOf(Case.Step).Where(exit => exit.IsTaskAction).ToList();
            var id = DataValue.Of(person.ToString("D"));
            var ledger = DataValue.Parse(Case.StepActors);
            return actions.Count > 0 && actions.All(exit => exit.Rights is { } rights
                && ((rights.EffectiveNotStarter && Case.StartedBy == person)
                    || rights.NotActorOf.OrEmpty().Any(step => ledger.Find(step)?.AsList()?.Contains(id) == true)));
        }

        /// <summary>Gives the task to a person, who holds it and is one of its candidates from then on.</summary>
        public void Hand(WorkTask task, Guid person, HistoryKind kind, string cause, string? note)
        {
            var value = person.ToString("D");
            if (!task.Candidates.Any(candidate => candidate.Kind == CandidateKind.User && candidate.Value == value))
            {
                task.Candidates.Add(new TaskCandidate { Kind = CandidateKind.User, Value = value });
            }

            task.Status = WorkTaskStatus.Reserved;
            task.Assignee = person;
            task.AssignedAt = _context.Now;
            task.Version++;
            Line(kind, line =>
            {
                line.TaskId = task.Id;
                line.Subject = person;
                line.CommentText = note;
            });
            Tell(FactKind.TaskAssigned, fact => fact with { Task = task, Subject = person, Cause = cause });
        }

        public static bool IsCandidate(WorkTask task, Actor actor)
        {
            var id = actor.Id.ToString("D");
            return task.Candidates.Any(candidate => candidate.Kind switch
            {
                CandidateKind.User => candidate.Value == id,
                CandidateKind.Group => actor.Groups.Contains(candidate.Value),
                CandidateKind.Permission => actor.Permissions.Contains(candidate.Value),
                _ => false,
            });
        }

        public bool Matches(ActorRule rule, Actor actor) =>
            People(rule).Contains(actor.Id)
            || rule.Groups.OrEmpty().Any(group => actor.Groups.Contains(group.Qualified(_definition.Owner)))
            || (rule.Permission is { } permission && actor.Permissions.Contains(permission));

        public bool Permitted(Transition transition, Actor actor)
        {
            if (transition.Rights is not { } rights)
            {
                return true;
            }

            if (rights.Allow is { } allow && !Matches(allow, actor))
            {
                return false;
            }

            if (rights.EffectiveNotStarter && Case.StartedBy == actor.Id)
            {
                return false;
            }

            var id = DataValue.Of(actor.Id.ToString("D"));
            var ledger = DataValue.Parse(Case.StepActors);
            return !rights.NotActorOf.OrEmpty().Any(step => ledger.Find(step)?.AsList()?.Contains(id) == true);
        }

        /// <summary>Why the action is refused, or null when it may be taken.</summary>
        public Result? Refusal(Transition transition, Actor actor, ManualAction action)
        {
            if (!Permitted(transition, actor))
            {
                return Result.Failure(WorkflowErrors.Action.NotPermitted);
            }

            if (!RuleEvaluator.Holds(transition.Condition, Scope()))
            {
                return Result.Failure(WorkflowErrors.Action.ConditionFalse);
            }

            var invalid = new List<string>();
            if (transition.EffectiveRequiresComment && string.IsNullOrWhiteSpace(action.Comment))
            {
                invalid.Add("comment");
            }

            var reasons = transition.ReasonList is { } list ? _definition.Document.ReasonLists?.Find(list) : null;
            if (action.Reason is null ? transition.EffectiveRequiresReason : reasons?.Any(reason => reason.Code == action.Reason) != true)
            {
                invalid.Add("reason");
            }

            var form = transition.Form.OrEmpty();
            invalid.AddRange(action.Inputs.Keys.Where(key => form.All(field => field.Key != key)));
            foreach (var field in form)
            {
                var value = action.Inputs.Find(field.Key);
                if (value is null or DataNull)
                {
                    if (field.EffectiveRequired)
                    {
                        invalid.Add(field.Key);
                    }
                }
                else if (_definition.FindVariable(field.Key) is not { } declaration || !VariableRules.Fits(declaration, value) || !Fits(field, value))
                {
                    invalid.Add(field.Key);
                }
            }

            return invalid.Count == 0 ? null : Result.Failure([.. invalid.Select(key => WorkflowErrors.Action.InputsInvalid with { Field = key })]);
        }

        /// <summary>Writes the person into the ledger of the current step, which `notActorOf` reads.</summary>
        public void Remember(Actor actor)
        {
            var ledger = DataValue.Parse(Case.StepActors).AsMap() ?? OrderedMap<DataValue>.Empty;
            var people = (ledger.Find(Case.Step)?.AsList()).OrEmpty().Append(DataValue.Of(actor.Id.ToString("D"))).Distinct().TakeLast(50);
            Case.StepActors = new DataMap(ledger.Set(Case.Step, DataValue.ListOf(people))).ToJson();
        }

        private static bool Fits(FormField field, DataValue value) => value switch
        {
            DataNumber number => (field.Min is not { } min || number.Value >= min) && (field.Max is not { } max || number.Value <= max),
            DataText text => (field.MaxLength is not { } length || text.Value.Length <= length)
                && (field.Type != FormFieldType.Select || field.Options is null || field.Options.Any(option => option.Value == value)),
            DataList list => field.Type != FormFieldType.Multiselect || field.Options is null
                || list.Items.All(item => field.Options.Any(option => option.Value == item)),
            _ => true,
        };

        private List<(CandidateKind Kind, string Value)> Candidates(ActorRule? rule, WorkTask? task = null)
        {
            var candidates = new List<(CandidateKind, string)>();
            if (rule is null)
            {
                return candidates;
            }

            candidates.AddRange(People(rule, task).Select(person => (CandidateKind.User, person.ToString("D"))));
            candidates.AddRange(rule.Groups.OrEmpty().Select(group => (CandidateKind.Group, group.Qualified(_definition.Owner))));
            if (rule.Permission is { } permission)
            {
                candidates.Add((CandidateKind.Permission, permission));
            }

            return candidates;
        }

        /// <summary>
        /// The people a rule names one by one, in order: its users as written, the manager it asks for, the starter.
        /// With a task, `holder` means the person who holds it, or its named candidates while nobody does.
        /// </summary>
        private List<Guid> People(ActorRule rule, WorkTask? task = null)
        {
            var people = new List<Guid>();
            var scope = Scope();

            static void Add(List<Guid> into, DataValue? value)
            {
                foreach (var item in value is DataList list ? list.Items : [value ?? DataValue.Null])
                {
                    if (item is DataText text && Guid.TryParse(text.Value, out var id) && !into.Contains(id))
                    {
                        into.Add(id);
                    }
                }
            }

            foreach (var user in rule.Users.OrEmpty())
            {
                Add(people, user switch
                {
                    LiteralUser literal => DataValue.Of(literal.Subject),
                    ReferenceUser reference => RuleEvaluator.Read(reference.Path, scope),
                    _ => null,
                });
            }

            if (rule.ManagerOf is { } managerOf)
            {
                var subjects = new List<Guid>();
                Add(subjects, managerOf.Of switch
                {
                    StarterSubject when Case.StartedBy is { } starter => DataValue.Of(starter.ToString("D")),
                    HolderSubject when task?.Assignee is { } held => DataValue.Of(held.ToString("D")),
                    ReferenceSubject reference => RuleEvaluator.Read(reference.Path, scope),
                    _ => null,
                });
                var source = managerOf.EffectiveSource(_definition.Owner);
                var managers = _context.Managers
                    .Where(link => subjects.Contains(link.Subject) && link.Source == source && link.Relation == managerOf.EffectiveRelation)
                    .Select(link => link.Manager);
                foreach (var manager in managers.Where(manager => !people.Contains(manager)).ToList())
                {
                    people.Add(manager);
                }
            }

            if (rule.HasStarter && Case.StartedBy is { } person && !people.Contains(person))
            {
                people.Add(person);
            }

            if (rule.HasHolder && task is not null)
            {
                IEnumerable<Guid> holders = task.Assignee is { } holder
                    ? [holder]
                    : task.Candidates.Where(candidate => candidate.Kind == CandidateKind.User).Select(candidate => Guid.Parse(candidate.Value));
                foreach (var one in holders.Where(one => !people.Contains(one)).ToList())
                {
                    people.Add(one);
                }
            }

            return people;
        }

        // ---- record ---------------------------------------------------------------------------------------------

        public void Line(HistoryKind kind, Action<HistoryEntry> fill)
        {
            var line = new HistoryEntry
            {
                Id = Guid.NewGuid(),
                CaseId = Case.Id,
                Seq = ++Case.LastSeq,
                Kind = kind,
                ActorId = _actor?.Id,
                Client = _context.Client,
                At = _context.Now,
            };
            fill(line);
            _work.Add(line);
        }

        public void Tell(FactKind kind, Func<EngineFact, EngineFact> fill) =>
            _work.Add(fill(new EngineFact(kind, ++Case.EventSeq, _context.Now)));
    }
}
