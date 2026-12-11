namespace Workflow.Domain.Cases;

public enum WorkTaskStatus
{
    Ready,
    Reserved,
    Completed,
    Cancelled,
}

public enum CandidateKind
{
    User,
    Group,
    Permission,
}

/// <summary>A piece of human work created by a task step.</summary>
public sealed class WorkTask
{
    internal WorkTask()
    {
    }

    public Guid Id { get; internal set; }

    public Guid CaseId { get; internal set; }

    public string DefinitionKey { get; internal set; } = string.Empty;

    public string Step { get; internal set; } = string.Empty;

    public int StepVisit { get; internal set; }

    public string TitleEn { get; internal set; } = string.Empty;

    public string TitleAr { get; internal set; } = string.Empty;

    public string? QueueCode { get; internal set; }

    public WorkTaskStatus Status { get; internal set; }

    /// <summary>The person who holds the task, while it is Reserved.</summary>
    public Guid? Assignee { get; internal set; }

    public DateTime? AssignedAt { get; internal set; }

    /// <summary>True: a candidate must claim the task before acting on it.</summary>
    public bool HolderOnly { get; internal set; }

    /// <summary>The code of the transition the task was completed with.</summary>
    public string? Outcome { get; internal set; }

    public Guid? CompletedBy { get; internal set; }

    /// <summary>What the person entered with a vote, as JSON; a vote that does not decide changes no variable.</summary>
    public string? Inputs { get; internal set; }

    /// <summary>The holder who handed the task to the person who holds it now.</summary>
    public Guid? DelegatedBy { get; internal set; }

    public DateTime? CompletedAt { get; internal set; }

    public DateTime? DueAt { get; internal set; }

    public int Priority { get; internal set; }

    public DateTime CreatedAt { get; internal set; }

    public long Version { get; internal set; }

    public ICollection<TaskCandidate> Candidates { get; } = [];

    public bool IsOpen => Status is WorkTaskStatus.Ready or WorkTaskStatus.Reserved;
}

/// <summary>Who may claim a task: a person, a group (`source:CODE`) or a permission code.</summary>
public sealed class TaskCandidate
{
    internal TaskCandidate()
    {
    }

    public CandidateKind Kind { get; internal set; }

    public string Value { get; internal set; } = string.Empty;
}

public enum WorkJobStatus
{
    Ready,
    Completed,
    Failed,
    Cancelled,
}

/// <summary>A piece of work a client system does for a job step; it answers with complete or fail.</summary>
public sealed class WorkJob
{
    internal WorkJob()
    {
    }

    public Guid Id { get; internal set; }

    public Guid CaseId { get; internal set; }

    public string Step { get; internal set; } = string.Empty;

    public int StepVisit { get; internal set; }

    public string JobType { get; internal set; } = string.Empty;

    public string Input { get; internal set; } = "{}";

    public WorkJobStatus Status { get; internal set; }

    public int Attempt { get; internal set; }

    public string? Result { get; internal set; }

    public string? ErrorCode { get; internal set; }

    public string? LastError { get; internal set; }

    public DateTime DeadlineAt { get; internal set; }

    public DateTime CreatedAt { get; internal set; }

    public DateTime? CompletedAt { get; internal set; }

    public long Version { get; internal set; }

    public bool IsOpen => Status == WorkJobStatus.Ready;
}

public enum HistoryKind
{
    CaseOpened,
    StepChanged,
    VariablesChanged,
    TaskClaimed,
    TaskAllocated,
    TaskReleased,
    JobAttemptFailed,
    TaskOverdue,
    MessageApplied,
    MessageKept,
    TimerSkipped,
    ArrivalCounted,
    ArrivalDiscarded,
    VoteRecorded,
    TaskDelegated,
    TaskReassigned,
    TaskEscalated,
    CaseCancelled,
    CaseClosed,
}

/// <summary>One line of the case's record. Append-only; ordered by <see cref="Seq"/>, never by time.</summary>
public sealed class HistoryEntry
{
    internal HistoryEntry()
    {
    }

    public Guid Id { get; internal set; }

    public Guid CaseId { get; internal set; }

    public long Seq { get; internal set; }

    public HistoryKind Kind { get; internal set; }

    public string? Transition { get; internal set; }

    public string? FromStep { get; internal set; }

    public string? ToStep { get; internal set; }

    public string? TriggerKind { get; internal set; }

    public Guid? ActorId { get; internal set; }

    public string? Client { get; internal set; }

    public Guid? TaskId { get; internal set; }

    /// <summary>The other row the line is about (a job).</summary>
    public Guid? RefId { get; internal set; }

    /// <summary>The other person of the line: the new or the previous holder.</summary>
    public Guid? Subject { get; internal set; }

    public string? CommentText { get; internal set; }

    public string? ReasonCode { get; internal set; }

    /// <summary>The inputs of a manual action, JSON; sensitive values masked.</summary>
    public string? Inputs { get; internal set; }

    /// <summary>The kind's own values, one flat JSON object.</summary>
    public string? Details { get; internal set; }

    public DateTime At { get; internal set; }
}

public enum TimerKind
{
    /// <summary>Fires a timer transition of the step.</summary>
    Transition,

    /// <summary>Marks a task overdue at its due time.</summary>
    TaskDue,

    /// <summary>Fires one entry of a task's escalation chain; the reference is the index of the entry.</summary>
    Escalation,
}

public enum TimerStatus
{
    Pending,
    Fired,
    Cancelled,
    Failed,
}

/// <summary>Something the engine does later, at <see cref="DueAt"/>. Any pod may fire it; the case's row version lets one win.</summary>
public sealed class WorkTimer
{
    internal WorkTimer()
    {
    }

    public Guid Id { get; internal set; }

    public Guid CaseId { get; internal set; }

    public Guid? TaskId { get; internal set; }

    public TimerKind Kind { get; internal set; }

    /// <summary>The transition code, or the task id.</summary>
    public string Ref { get; internal set; } = string.Empty;

    /// <summary>The visit of the step that armed the timer; a timer of a visit the case has left never fires.</summary>
    public int StepVisit { get; internal set; }

    public DateTime DueAt { get; internal set; }

    public TimerStatus Status { get; internal set; }

    public int Attempts { get; internal set; }

    public string? LastError { get; internal set; }

    /// <summary>The worker round that holds the timer until <see cref="LeaseUntil"/>; no other pod fires it meanwhile.</summary>
    public string? LeaseOwner { get; internal set; }

    public DateTime? LeaseUntil { get; internal set; }

    public DateTime CreatedAt { get; internal set; }

    public long Version { get; internal set; }

    public bool IsPending => Status == TimerStatus.Pending;

    /// <summary>After a failed attempt: try again later, or give up after the last allowed attempt.</summary>
    public void Postpone(DateTime now, TimeSpan backoff, TimeSpan maxBackoff, int maxAttempts, string error)
    {
        Attempts++;
        LastError = error is { Length: > 2000 } ? error[..2000] : error;
        if (Attempts >= maxAttempts)
        {
            Status = TimerStatus.Failed;
        }
        else
        {
            var wait = backoff * Math.Pow(2, Math.Min(Attempts - 1, 20));
            DueAt = now + (wait < maxBackoff ? wait : maxBackoff);
        }

        LeaseOwner = null;
        LeaseUntil = null;
        Version++;
    }
}

/// <summary>
/// A message that arrived before a step waited for it and that its declaration says to keep. It belongs to a case,
/// or to a business key while no case exists; it is offered again when a waiting step is entered.
/// </summary>
public sealed class KeptMessage
{
    internal KeptMessage()
    {
    }

    public Guid Id { get; internal set; }

    public Guid MessageId { get; internal set; }

    public string Name { get; internal set; } = string.Empty;

    public Guid? CaseId { get; internal set; }

    public string DefinitionKey { get; internal set; } = string.Empty;

    public string Scope { get; internal set; } = "*";

    public string? BusinessKey { get; internal set; }

    public string Payload { get; internal set; } = "{}";

    public DateTime ReceivedAt { get; internal set; }

    public DateTime ExpiresAt { get; internal set; }

    /// <summary>A message kept for a business key that has no open case yet.</summary>
    public static KeptMessage ForKey(Guid messageId, string name, string definitionKey, string scope, string businessKey, string payload, DateTime now, TimeSpan keepFor) => new()
    {
        Id = Guid.NewGuid(),
        MessageId = messageId,
        Name = name,
        DefinitionKey = definitionKey,
        Scope = scope,
        BusinessKey = businessKey,
        Payload = payload,
        ReceivedAt = now,
        ExpiresAt = now + keepFor,
    };
}

/// <summary>A request that was applied once (`msg:&lt;message id&gt;`): a second delivery of it changes nothing.</summary>
public sealed class AppliedRequest(string requestKey, DateTime appliedAt)
{
    public string RequestKey { get; private set; } = requestKey;

    public DateTime AppliedAt { get; private set; } = appliedAt;
}
