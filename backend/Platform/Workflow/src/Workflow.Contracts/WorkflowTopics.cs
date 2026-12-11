namespace Workflow.Contracts;

/// <summary>
/// Kafka topics of the Workflow service (docs/WORKFLOW-PLAN.md §6.2 and §6.3). Producers and consumers reference these
/// constants, never a string copy. The service publishes the first four and reads the last one.
/// </summary>
public static class WorkflowTopics
{
    /// <summary>
    /// What happened to a case: started, step changed, completed, cancelled, suspended, resumed, version changed,
    /// incident raised or resolved, signal raised, and the answer to a command the service refused. Key = the root case
    /// id (for a refused command: the command's key), so the events of a whole case tree stay in sequence. Consumers:
    /// the client services.
    /// </summary>
    public const string Cases = "workflow.cases.v1";

    /// <summary>
    /// What happened to a task: created, assigned, released, completed, cancelled, overdue, escalated, and a request to
    /// notify someone. Key = the root case id. Consumers: the client services that follow the human work of their cases.
    /// </summary>
    public const string Tasks = "workflow.tasks.v1";

    /// <summary>
    /// Work the engine hands to another service: a job was created (once more for each retry) or cancelled. Key = the
    /// root case id. Consumers: the services that perform the job types.
    /// </summary>
    public const string Jobs = "workflow.jobs.v1";

    /// <summary>
    /// A version of a definition was published or retired. Key = definition key. Consumers: the client services that
    /// follow the processes they own.
    /// </summary>
    public const string Definitions = "workflow.definitions.v1";

    /// <summary>
    /// Commands in: start a case, deliver a message, complete or fail a job, cancel a case, update its variables, and
    /// directory updates (a person, an availability). A client service enqueues a command through its own outbox, in the
    /// transaction of its business change. One key for each case tree: <c>{definitionKey}|{businessKey}</c> for the
    /// start, then the <c>CommandKey</c> its events carry (the same string); a directory update is keyed by the subject.
    /// Consumer: the Workflow service only.
    /// </summary>
    public const string Commands = "workflow.commands.v1";
}
