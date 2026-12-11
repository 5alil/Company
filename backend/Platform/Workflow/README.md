# Workflow

The platform's generic business workflow engine. It moves cases through the steps of a versioned definition, gives
tasks to people, runs timers, hands jobs to other services and announces every change on Kafka. It names no host
system: a host's words reach it only as data (definitions, variables, commands).

Same shape as Authorization: the service (`src/Workflow.*`, port 5067, Oracle user `WORKFLOW`), its contracts and
the client package a host references (`src/Platform.Workflow.Client`). Build and test it with `backend/Workflow.slnf`.

The design and the implementation plan are in `docs/WORKFLOW-PLAN.md`; read its section 0 first.

## Background work, and how a scheduler outside the service takes it over

Everything the service does on its own clock is a **round** behind one port, `IBackgroundRounds`
(`src/Workflow.Application/Ports/IBackgroundRounds.cs`):

| Round | Every | What it does |
|---|---|---|
| `timers` | `Workflow:Workers:TimerPollSeconds` (5 s) | Fires the timers that are due: timer transitions, task deadlines, escalation entries, job timeouts and job retries. |
| `messages` | `Workflow:Messages:PendingPassSeconds` (30 s) | Drops the kept messages that expired and gives the ones kept for a business key to the case that opened for it. |

A round is safe to start on several pods at once and to start again after a failure: each item is claimed first with
a lease and handled in its own unit of work.

Who starts a round is the only thing that changes:

- **Today** the hosted service `WorkflowWorker` in each pod starts them (`Workflow:Workers:Enabled = true`).
- **With a scheduler in another service (Hangfire)** set `Workflow:Workers:Enabled = false` and let it call
  `POST /v1/operations/rounds/{name}/run` as a recurring job (permission `Workflow.Operations.Manage`).
  `GET /v1/operations/rounds` lists the rounds and how often each is meant to run. No code of the engine changes.

Jobs for client systems are not background work of this service. A client system hears `JobCreated` on
`workflow.jobs.v1`, or its worker asks for work with `POST /v1/jobs/activate` and gets each job with a lease; it
reports with `/v1/jobs/{id}/complete` or `/fail`. A worker that runs under Hangfire uses the same calls.
