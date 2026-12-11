namespace Workflow.Application.Configuration;

/// <summary>
/// The <c>Workflow</c> section of appsettings (docs/WORKFLOW-PLAN.md §6.7). Every key has a default, so an empty section
/// is valid; a wrong value stops the service at start (<see cref="Validate"/>).
/// <code>
/// "Workflow": {
///   "Workers": { "Enabled": false },
///   "Jobs": { "DefaultTimeout": "PT1H" }
/// }
/// </code>
/// </summary>
public sealed class WorkflowOptions
{
    public const string SectionName = "Workflow";

    public WorkflowEngineOptions Engine { get; set; } = new();

    public WorkflowWorkerOptions Workers { get; set; } = new();

    public WorkflowJobOptions Jobs { get; set; } = new();

    public WorkflowDistributionOptions Distribution { get; set; } = new();

    public WorkflowDefinitionOptions Definitions { get; set; } = new();

    public WorkflowRetentionOptions Retention { get; set; } = new();

    public WorkflowMessageOptions Messages { get; set; } = new();

    /// <summary>What is wrong with the settings, one line for each key; empty when they are valid.</summary>
    public IReadOnlyList<string> Validate()
    {
        var failures = new List<string>();

        void AtLeast(int value, int minimum, string section, string name)
        {
            if (value < minimum)
            {
                failures.Add($"{SectionName}:{section}:{name} must be at least {minimum}, not {value}.");
            }
        }

        void PositiveDuration(string? value, string section, string name)
        {
            if (!IsoDuration.TryParse(value, out var duration) || duration <= TimeSpan.Zero)
            {
                failures.Add($"{SectionName}:{section}:{name} must be a positive ISO-8601 duration such as PT30M or P7D, not '{value}'.");
            }
        }

        AtLeast(Engine.MaxAutomaticSteps, 1, nameof(Engine), nameof(Engine.MaxAutomaticSteps));
        AtLeast(Engine.CommandRetries, 0, nameof(Engine), nameof(Engine.CommandRetries));
        AtLeast(Workers.TimerPollSeconds, 1, nameof(Workers), nameof(Workers.TimerPollSeconds));
        AtLeast(Workers.TimerBatch, 1, nameof(Workers), nameof(Workers.TimerBatch));
        AtLeast(Workers.LeaseSeconds, 1, nameof(Workers), nameof(Workers.LeaseSeconds));
        AtLeast(Workers.MaxTimerAttempts, 1, nameof(Workers), nameof(Workers.MaxTimerAttempts));
        AtLeast(Jobs.DefaultLeaseSeconds, 1, nameof(Jobs), nameof(Jobs.DefaultLeaseSeconds));
        AtLeast(Jobs.DefaultRetries, 0, nameof(Jobs), nameof(Jobs.DefaultRetries));
        PositiveDuration(Jobs.DefaultTimeout, nameof(Jobs), nameof(Jobs.DefaultTimeout));
        AtLeast(Distribution.PassSeconds, 1, nameof(Distribution), nameof(Distribution.PassSeconds));
        AtLeast(Definitions.CacheMinutes, 1, nameof(Definitions), nameof(Definitions.CacheMinutes));
        AtLeast(Retention.HistoryDays, 1, nameof(Retention), nameof(Retention.HistoryDays));
        AtLeast(Retention.MessagingDays, 1, nameof(Retention), nameof(Retention.MessagingDays));
        AtLeast(Retention.IncidentDays, 1, nameof(Retention), nameof(Retention.IncidentDays));
        PositiveDuration(Messages.KeepFor, nameof(Messages), nameof(Messages.KeepFor));
        return failures;
    }
}

/// <summary><c>Workflow:Engine</c>: limits of one command.</summary>
public sealed class WorkflowEngineOptions
{
    /// <summary>
    /// Automatic steps a case may take in a row. One more raises an incident and faults the case, so a definition that
    /// loops cannot run for ever. At least 1.
    /// </summary>
    public int MaxAutomaticSteps { get; set; } = 32;

    /// <summary>Times a command is tried again from a clean read when another writer changed the case first. Zero or more.</summary>
    public int CommandRetries { get; set; } = 3;
}

/// <summary><c>Workflow:Workers</c>: the background workers of a pod. They claim their rows with a lease, so any number of pods run them.</summary>
public sealed class WorkflowWorkerOptions
{
    /// <summary>False runs the API alone, with no worker in this pod.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Seconds between two looks for due timers. At least 1.</summary>
    public int TimerPollSeconds { get; set; } = 5;

    /// <summary>Due timers one look claims at most. At least 1.</summary>
    public int TimerBatch { get; set; } = 50;

    /// <summary>Seconds a worker keeps the rows it claimed; after that another pod may take them. At least 1.</summary>
    public int LeaseSeconds { get; set; } = 60;

    /// <summary>Failed attempts after which a timer stops being tried and an incident is raised. At least 1.</summary>
    public int MaxTimerAttempts { get; set; } = 5;
}

/// <summary><c>Workflow:Jobs</c>: what applies to a job when its step says nothing.</summary>
public sealed class WorkflowJobOptions
{
    /// <summary>Seconds a worker that takes a job over HTTP holds it when it asks for no lease of its own. At least 1.</summary>
    public int DefaultLeaseSeconds { get; set; } = 300;

    /// <summary>Times a failed job is tried again. Zero or more.</summary>
    public int DefaultRetries { get; set; } = 3;

    /// <summary>How long one attempt may take before it counts as failed: an ISO-8601 duration.</summary>
    public string DefaultTimeout { get; set; } = "PT30M";

    /// <summary><see cref="DefaultTimeout"/> as a time span.</summary>
    public TimeSpan GetDefaultTimeout() =>
        IsoDuration.Parse(DefaultTimeout, $"{WorkflowOptions.SectionName}:{nameof(WorkflowOptions.Jobs)}:{nameof(DefaultTimeout)}");
}

/// <summary><c>Workflow:Distribution</c>: giving waiting tasks to the people of a queue.</summary>
public sealed class WorkflowDistributionOptions
{
    /// <summary>Seconds between two passes over the tasks that still wait for a person. At least 1.</summary>
    public int PassSeconds { get; set; } = 15;
}

/// <summary><c>Workflow:Definitions</c>: the compiled definitions a pod keeps in memory.</summary>
public sealed class WorkflowDefinitionOptions
{
    /// <summary>
    /// Minutes a pod keeps a compiled definition before it reads it again. The pod that publishes drops its own copy at
    /// once; this bounds how long another pod can still use the old one. At least 1.
    /// </summary>
    public int CacheMinutes { get; set; } = 10;
}

/// <summary><c>Workflow:Retention</c>: what the daily retention job deletes.</summary>
public sealed class WorkflowRetentionOptions
{
    /// <summary>Days a closed case and its history are kept, counted from the day it closed. At least 1.</summary>
    public int HistoryDays { get; set; } = 3650;

    /// <summary>Days the technical messaging rows are kept. At least 1.</summary>
    public int MessagingDays { get; set; } = 14;

    /// <summary>Days a resolved incident is kept. At least 1.</summary>
    public int IncidentDays { get; set; } = 90;
}

/// <summary><c>Workflow:Messages</c>: messages that arrive before a case waits for them.</summary>
public sealed class WorkflowMessageOptions
{
    /// <summary>How long an early message is kept for the case that will wait for it: an ISO-8601 duration.</summary>
    public string KeepFor { get; set; } = "P7D";

    /// <summary><see cref="KeepFor"/> as a time span.</summary>
    public TimeSpan GetKeepFor() =>
        IsoDuration.Parse(KeepFor, $"{WorkflowOptions.SectionName}:{nameof(WorkflowOptions.Messages)}:{nameof(KeepFor)}");
}
