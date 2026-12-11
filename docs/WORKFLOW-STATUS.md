# Workflow service: status

What the Workflow service does today and what is still open. One row per point; change the mark in the same commit
that changes the point. The design is in [WORKFLOW-PLAN.md](WORKFLOW-PLAN.md).

Marks: ✅ built and tested · ⚠️ built, not proven · ❌ not built.
"Tested" means the automated tests of `backend/Workflow.slnf`, which run on SQLite, unless the row says otherwise.
Rows 20 to 23 and 43, and of rows 27 to 30 and 35 the path the cluster test takes (a push queue, a setting, a working calendar, a move to a new version), are proven on the development cluster (Kubernetes, Oracle, Kafka, two pods), with the test in `backend/Platform/Workflow/deploy/qa`.

Last update: 2026-12-11, branch `feature/workflow`.

| # | Point | Mark | Note |
|---|---|---|---|
| 1 | Separate microservice with its own database schema | ✅ | |
| 2 | HTTP API: definitions, cases, tasks, jobs, messages, directory | ✅ | |
| 3 | Kafka commands in (consumer) | ✅ | |
| 4 | Kafka events out (outbox, same transaction) | ✅ | |
| 5 | Safe on several pods (row version, timer lease, job lease) | ✅ | |
| 6 | Definitions: import, validate, publish, versions | ✅ | |
| 7 | Cases: start, cancel, variables, history, business key | ✅ | |
| 8 | Steps: start, end, task, job, wait, route | ✅ | |
| 9 | Transitions: manual, automatic, timer, message, joined | ✅ | |
| 10 | Conditions and set-variable effects | ✅ | |
| 11 | Tasks: groups, claim, release, complete, due date | ✅ | |
| 12 | Jobs: create, complete, fail | ✅ | |
| 13 | Timers and the background worker | ✅ | |
| 14 | Messages: apply, keep, refuse, start a case, no duplicates | ✅ | |
| 15 | Parallel branches: join all, end early | ✅ | |
| 16 | Parallel branches: join any, count, none | ✅ | |
| 17 | Sub-cases (call another definition) | ✅ | |
| 18 | Events for child cases, in order | ✅ | |
| 19 | Directory: people, groups, managers | ✅ | |
| 20 | Database migrations (7) | ✅ | Applied to Oracle 23 on the development cluster by the chart's migration job |
| 21 | Dockerfile and Helm values | ✅ | Release `workflow-api`, two pods, on the development cluster |
| 22 | Run on real Oracle, Kafka, identity server | ✅ | 2026-12-11, see the README of the service |
| 23 | Tests over real HTTP and real Kafka | ✅ | `deploy/qa`: 56 checks over HTTP, commands over Kafka; run by hand against a cluster, not in the build |
| 24 | Voting (several people on one step) | ✅ | |
| 25 | Escalation (notify, reassign, move) | ✅ | Offsets count working hours where the step uses business time, see 28 |
| 26 | Delegate and reassign | ✅ | |
| 27 | Automatic distribution, retain, queue endpoints | ✅ | `roundRobin`, `shortestQueue`, `capacityPerPerson`, round `distribution`, `GET /v1/queues`, `GET /v1/tasks/administer`. The limit is soft across pods; a person who is away is not skipped |
| 28 | Business calendars (working hours) | ✅ | `PUT /v1/calendars/{owner}/{code}`; task deadlines, escalation offsets, timer transitions and suspend/resume count working hours |
| 29 | Durations from settings, settings endpoints | ✅ | `PUT /v1/settings/{owner}/{key}?scope=`; also `settings.<key>` in conditions |
| 30 | Notify effect on actions | ✅ | A group among the recipients is sent as its people, one by one |
| 31 | Incidents: raise, list, resolve | ✅ | A data error at case start leaves no incident |
| 32 | Suspend, resume, move a case | ✅ | API only, no Kafka command |
| 33 | Job retries, leases, timeouts | ✅ | |
| 34 | Deadlock transition | ✅ | |
| 35 | Move running cases to a new version | ✅ | `POST /v1/migrations` (plan and check), `/execute`, `/cancel`, `GET`; round `migrations`; event `CaseVersionChanged`. A case moves where it stands; what cannot move is refused with the reason |
| 36 | Read rules per case | ✅ | Case, history, task and the list; anything else answers 404. The list knows the starter, the tasks, and the groups and permission of `access` |
| 37 | Audit of definition changes | ✅ | Definitions, settings and calendars, through the platform's audit topic |
| 38 | Retention cleanup | ✅ | Round `retention`, hourly, one pod at a time; closed cases, technical rows, resolved incidents |
| 39 | Client library for other systems | ✅ | `Platform.Workflow.Client`: `IWorkflowCommands` over the outbox, `WorkflowEventReader`, `CaseSeqGuard`, `IWorkflowJobHandler`, `WorkflowJobDispatcher`, `AddWorkflowClient`; guide in `backend/Platform/Workflow/docs/INTEGRATION-GUIDE.md`. No typed HTTP client: other systems generate one from `openapi.json` |
| 40 | OpenAPI and AsyncAPI files | ✅ | `backend/Platform/Workflow/docs/api/openapi.json` (39 paths) and `asyncapi.json` (5 topics, 34 messages); two tests hold them against the service and the contracts |
| 41 | Background work behind one port, ready for an outside scheduler | ✅ | See the README of the service |
| 42 | The outside scheduler (Hangfire) starting the rounds | ❌ | Waits for the Scheduler service |
| 43 | Reached through the gateway under `/api/workflow` | ✅ | `web-bff` built from this branch and deployed on the development cluster; four checks of the cluster test go through it |
