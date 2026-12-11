namespace Workflow.Domain.Cases;

public enum CaseStatus
{
    Running,
    Completed,
    Cancelled,
}

/// <summary>One run of a definition version. Only the engine changes it.</summary>
public sealed class WorkflowCase
{
    internal WorkflowCase()
    {
    }

    public Guid Id { get; internal set; }

    /// <summary>The definition version the case is pinned to for its whole life.</summary>
    public Guid DefinitionId { get; internal set; }

    public string DefinitionKey { get; internal set; } = string.Empty;

    public int DefinitionVersion { get; internal set; }

    public string Owner { get; internal set; } = string.Empty;

    public string? BusinessKey { get; internal set; }

    /// <summary>`key|scope|businessKey` while the case is open, else null: the unique key that allows one open case per business key.</summary>
    public string? OpenSlot { get; internal set; }

    public string Scope { get; internal set; } = "*";

    public CaseStatus Status { get; internal set; }

    public string Step { get; internal set; } = string.Empty;

    public string? PreviousStep { get; internal set; }

    /// <summary>Grows each time the case enters a step, so two visits of one step are told apart.</summary>
    public int StepVisit { get; internal set; }

    public DateTime StepEnteredAt { get; internal set; }

    public string? Outcome { get; internal set; }

    public int Priority { get; internal set; }

    /// <summary>The variables of the case, one JSON object.</summary>
    public string Data { get; internal set; } = "{}";

    /// <summary>Per step code, the people who took a manual action there (JSON); read by `notActorOf`.</summary>
    public string StepActors { get; internal set; } = "{}";

    public Guid? StartedBy { get; internal set; }

    public string? StartedByClient { get; internal set; }

    public DateTime StartedAt { get; internal set; }

    public DateTime? ClosedAt { get; internal set; }

    /// <summary>The sequence of the last history line.</summary>
    public long LastSeq { get; internal set; }

    /// <summary>The sequence of the last published event.</summary>
    public long EventSeq { get; internal set; }

    /// <summary>The row's concurrency token: grows on every engine write.</summary>
    public long Version { get; internal set; }

    public bool IsOpen => Status == CaseStatus.Running;

    /// <summary>The Kafka key of everything about this case: one partition, so one order.</summary>
    public string CommandKey => DefinitionKey + "|" + (BusinessKey ?? Id.ToString("D"));
}
