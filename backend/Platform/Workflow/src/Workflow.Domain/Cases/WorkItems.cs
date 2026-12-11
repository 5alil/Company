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
