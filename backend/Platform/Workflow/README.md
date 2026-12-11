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

## Running on a cluster, and the test that proves it

The service ships as one image (`deploy/Dockerfile`, build context `backend/`) on the shared chart
(`backend/deploy/helm/platform-service` with `deploy/helm/values.yaml`). The chart's pre-install job runs the image with
`--migrate`, which applies the migrations and exits; the pods never migrate outside Development. What the release needs
in the cluster before it is installed:

- an Oracle user (schema) and its connection string as `ConnectionStrings__WorkflowDb` in the Secret `workflow-api-settings`;
- the Kafka topics and the Kafka user of `backend/deploy/kafka/` (five `workflow.*` topics, the dead-letter twin of the
  commands topic, the user `workflow-api`), and that user's password in the Secret `workflow-api`;
- the Kafka cluster's CA in the Secret the chart mounts.

`deploy/qa/` holds the test that runs against such a cluster, over real HTTP, Oracle and Kafka:

- `workflow.js` (k6, 35 checks): sign-in through the gateway, permissions arriving over Kafka, a definition imported and
  published, then cases through a task, a job with a retry, a message, a timer, a suspension and a business failure,
  with idempotent repeats. It starts no pod of its own: it runs in a pod that already has a test account in its
  environment (`QA_USER`, `QA_PASSWORD`).
- `kafka-commands.sh`: sends `StartCase` and `CancelCase` on `workflow.commands.v1` as a client system does, with a Kafka
  user of its own that may only write that topic.

First real run, 2026-12-11, on the development cluster (Kubernetes, Oracle 23, Strimzi Kafka, two pods): the five
migrations applied, all 35 checks passed, also while one of the two pods was deleted in the middle of the run; every
event of the run was in Kafka (the outbox was empty afterwards) and the commands sent over Kafka started and cancelled
a case, the one that named no case was answered with `CommandRejected`.
