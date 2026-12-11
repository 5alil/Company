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
            if (!work.Case.IsOpen || timer.StepVisit != work.Case.StepVisit || (timer.Kind == TimerKind.TaskDue && task is not { IsOpen: true }))
            {
                timer.Status = TimerStatus.Cancelled;
                return Result.Success();
            }

            timer.Status = TimerStatus.Fired;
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

            foreach (var exit in _definition.ExitsOf(step.Code).Where(exit => exit.Trigger == TransitionTrigger.Timer))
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
            var queue = _definition.FindQueue(block.Queue);
            var candidates = Candidates(block.Actors ?? queue?.Audience);
            if (candidates.Count == 0)
            {
                candidates = Candidates(block.Fallback);
            }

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
            }

            Guid? holder = block.Assignment switch
            {
                TaskAssignment.Starter => Case.StartedBy,
                TaskAssignment.Direct when candidates is [(CandidateKind.User, var only)] => Guid.Parse(only),
                _ => null,
            };
            if (holder is { } person)
            {
                Assign(task, person, HistoryKind.TaskAllocated, "Allocated");
            }
        }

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

        private List<(CandidateKind Kind, string Value)> Candidates(ActorRule? rule)
        {
            var candidates = new List<(CandidateKind, string)>();
            if (rule is null)
            {
                return candidates;
            }

            candidates.AddRange(People(rule).Select(person => (CandidateKind.User, person.ToString("D"))));
            candidates.AddRange(rule.Groups.OrEmpty().Select(group => (CandidateKind.Group, group.Qualified(_definition.Owner))));
            if (rule.Permission is { } permission)
            {
                candidates.Add((CandidateKind.Permission, permission));
            }

            return candidates;
        }

        /// <summary>The people a rule names one by one: its users, the manager it asks for, and the starter.</summary>
        private HashSet<Guid> People(ActorRule rule)
        {
            var people = new HashSet<Guid>();
            var scope = Scope();

            void Add(DataValue? value)
            {
                foreach (var item in value is DataList list ? list.Items : [value ?? DataValue.Null])
                {
                    if (item is DataText text && Guid.TryParse(text.Value, out var id))
                    {
                        people.Add(id);
                    }
                }
            }

            foreach (var user in rule.Users.OrEmpty())
            {
                Add(user switch
                {
                    LiteralUser literal => DataValue.Of(literal.Subject),
                    ReferenceUser reference => RuleEvaluator.Read(reference.Path, scope),
                    _ => null,
                });
            }

            if (rule.ManagerOf is { } managerOf)
            {
                var subjects = new HashSet<Guid>();
                (people, subjects) = (subjects, people);
                Add(managerOf.Of switch
                {
                    StarterSubject when Case.StartedBy is { } starter => DataValue.Of(starter.ToString("D")),
                    ReferenceSubject reference => RuleEvaluator.Read(reference.Path, scope),
                    _ => null,
                });
                (people, subjects) = (subjects, people);
                var source = managerOf.EffectiveSource(_definition.Owner);
                people.UnionWith(_context.Managers
                    .Where(link => subjects.Contains(link.Subject) && link.Source == source && link.Relation == managerOf.EffectiveRelation)
                    .Select(link => link.Manager));
            }

            if (rule.HasStarter && Case.StartedBy is { } person)
            {
                people.Add(person);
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
