# Background Jobs Plan

| | |
|---|---|
| Status | **In progress** (2026-12-10). J0 done; **J1 done**: the published `DevDad.Hangfire.Oracle` 1.0.4 fails on Oracle (ORA-01745 in the delayed/recurring schedulers), so its v1.0.4 source is vendored with a one-line fix as `BB.Jobs.OracleStorage` (fallback (b)); Hangfire 1.8.25 pinned. J2–J7 not started |
| Date | 2026-12-10 |
| Branch | `feature/background-jobs` (from `main` @ `11043fd`) |
| Scope | Business background jobs with **Hangfire on Oracle**: one **`<Service>.Worker`** deployable per business service, Hangfire tables inside the service's own schema with the `HF_` prefix, a shared **`BB.Jobs`** building block, a job management API in every worker, routing and a cross-service overview in **`Web.Bff`**, and a **Jobs** screen in React (no Hangfire Dashboard) |
| Target | Kubernetes, **several pods** of every worker |
| Related | [CACHING-REALTIME-PLAN.md](CACHING-REALTIME-PLAN.md), [LOGGING-PLAN.md](LOGGING-PLAN.md) (§7 `BackgroundRun`), [METRICS.md](METRICS.md), [EVENT-COMPATIBILITY.md](EVENT-COMPATIBILITY.md), [AUDIT-PLAN.md](AUDIT-PLAN.md), [AUTH-PLAN.md](AUTH-PLAN.md), [ROUND3-FIXES.md](ROUND3-FIXES.md) (A-02 `IJobLock`) |

The plan in one paragraph: every business service that needs jobs gets a second deployable, **`Sales.Worker`** next
to `Sales.Api`. The worker is an ASP.NET Core app that hosts the **Hangfire Server** and the service's **job management
API**. It references the service's own `Application` and `Infrastructure` projects, so a job is a thin class that calls
a use case of the same service on the same `SALES` schema. Hangfire's tables live in that schema with the **`HF_`**
prefix (`SALES.HF_JOB`, ...), so each service has its own isolated job store and only its own workers see its jobs.
Everything common (Hangfire + Oracle storage setup, one stable dispatcher, job definitions with stable IDs, run history,
progress, the management endpoints, permissions, logs and metrics) lives in **`BB.Jobs`**, so a worker's `Program.cs`
is a few lines. React never talks to Hangfire: it calls `Web.Bff`, which forwards `/api/jobs/<service>/...` to the
owning worker and offers one overview endpoint that asks every worker at once. The Hangfire Dashboard is not used.

---

## Contents

1. [Decisions](#1-decisions)
2. [Where we start from](#2-where-we-start-from)
3. [Architecture](#3-architecture)
4. [Oracle storage and the Hangfire provider](#4-oracle-storage-and-the-hangfire-provider)
5. [BB.Jobs (new building block)](#5-bbjobs-new-building-block)
6. [The worker project](#6-the-worker-project)
7. [Job definitions, runs and progress](#7-job-definitions-runs-and-progress)
8. [Management API (every worker)](#8-management-api-every-worker)
9. [Web.Bff](#9-webbff)
10. [Frontend: the Jobs module](#10-frontend-the-jobs-module)
11. [Security, permissions and audit](#11-security-permissions-and-audit)
12. [Many pods, upgrades and failure behaviour](#12-many-pods-upgrades-and-failure-behaviour)
13. [Deployment and local run](#13-deployment-and-local-run)
14. [Phases and deliverables](#14-phases-and-deliverables)
15. [Still open](#15-still-open)
16. [Out of scope](#16-out-of-scope)

---

## 1. Decisions

| # | Decision | Why |
|---|---|---|
| D1 | **Hangfire** is the job engine (Hangfire.Core + Hangfire.AspNetCore 1.8.x, LGPL, no Pro features) | Team choice; recurring, delayed and fire-and-forget jobs, retries and multi-server processing out of the box |
| D2 | One **`<Service>.Worker`** deployable per business service that has jobs (`Sales.Worker`, `Inventory.Worker`, later `Payments.Worker`). It is separate from `<Service>.Api`: its own image, Helm release, replicas and resources | Jobs run on the service's business without sharing the API's process, scaling or restarts |
| D3 | The worker **references `<Service>.Application` and `<Service>.Infrastructure`**. The business logic of a job is a normal use case in `<Service>.Application/Features/...`; the job class in the worker only maps input and calls it | No duplicated business rules; the use case is unit-tested like any other and the API can reuse it |
| D4 | Hangfire tables, indexes and sequences live **in the service's own schema** (`SALES`, `INVENTORY`) with the **`HF_` prefix**. `HF_` is reserved for the provider; our own job tables use `JOB_` | Isolation per service with no extra schema or user; names never clash with business tables |
| D5 | Oracle provider: **`BB.Jobs.OracleStorage`**, a vendored copy of the **`DevDad.Hangfire.Oracle` v1.0.4** source (MIT, upstream commit `6cb2b8c`, namespace `Hangfire.Oracle.Core` kept) with the J1 fix (bind names `:from`/`:to` → `:fromScore`/`:toScore` in `GetFirstByLowestScoreFromSet`). The published 1.0.4 package fails on every Oracle version (ORA-01745: the Delayed and Recurring schedulers never run). Go back to the package once upstream releases the fix and it passes the J1 checklist. Rejected: `TH.Hangfire.Oracle` / fsbflavio (GPL-2.0), `Hangfire.Oracle.Core` 1.3.24 (Hangfire 1.7, ODP.NET 2.19, deprecated `Dapper.Oracle`), `Uinfor.Hangfire.Oracle` (2021), `Hangfire.FluentNHibernateStorage` (NHibernate). Quartz.NET not needed. Decided in J1, see §14 "As built (phase J1)" | Hangfire has no first-party Oracle storage; this is the only MIT, .NET 10, Hangfire 1.8 provider, and with the fix it passed the whole J1 checklist on our Oracle 23ai |
| D6 | Hangfire stays behind **our own abstractions** (`BB.Jobs`): job definitions, run IDs, states and the management API never expose Hangfire types | The provider (or engine) can change without touching the BFF, React or the jobs themselves |
| D7 | Hangfire stores **one stable method** for every job: `JobDispatcher.RunAsync(definitionId, inputJson, ...)`. The business job class is resolved from the definition ID at run time | Queued jobs survive renames and rolling upgrades; storage never holds business type names |
| D8 | Every job has a **stable definition ID** `<service>.<area>.<action>` (e.g. `sales.messaging.purge`), English and Arabic names, a typed input record and default settings (schedule, time zone, retries, concurrency) | The UI and the API speak in definitions, not in Hangfire method names |
| D9 | Run history for the UI is our own table **`JOB_RUNS`** (+ `JOB_RUN_EVENTS`) in the service schema, written by a Hangfire state filter. Progress is stored on the run row | Filtering by definition, state and time range with paging (Hangfire's monitoring API pages per state only); history longer than Hangfire's own expiry; survives a provider change |
| D10 | Pause/resume of recurring jobs is ours: **`JOB_SCHEDULES`** (definition ID, paused, paused by/at). Changing the cron from the UI is **not** in v1 | Hangfire has no pause; every replica re-registers recurring jobs at start, so the paused flag must be persisted |
| D11 | `JOB_RUNS`, `JOB_RUN_EVENTS`, `JOB_SCHEDULES` are EF entities configured by `BB.Jobs` and applied in the service's `DbContext` (same pattern as inbox/outbox/idempotency), so they come with the service's normal EF migrations (`Sales.Api --migrate`). The `HF_` objects are created by **`Sales.Worker --migrate`** | One owner per kind of object; follows the existing migration pipeline |
| D12 | The worker hosts **only** jobs, the management API, health/readiness/metrics and the **outbox publisher** (jobs write audit and realtime messages through the outbox). Kafka consumers and manifest publishers stay in the API | No second consumer group member doing API work; no duplicate manifests |
| D13 | The **API is the single publisher** of the service's permissions manifest and realtime topics. The job permissions (`Sales.Jobs.View`, `Sales.Jobs.Manage`) are declared there; the worker only enforces them | The manifest is keyed by service name: two publishers would overwrite each other's lists |
| D14 | A job requested **by the API** (as part of a business transaction) is written to an intra-service outbox table **`JOB_REQUESTS`** in the same transaction; the worker moves it into Hangfire. The API never references Hangfire. Built when the first use case needs it (§15) | Atomic with the business change, decoupled from the engine |
| D15 | `Web.Bff` forwards **`/api/jobs/<service>/{**}`** to `<service>-worker` (YARP, like every service) and adds one BFF-native endpoint **`GET /api/jobs/overview`** that queries every worker concurrently with a timeout | Same routing model as today; one call for the landing page; one worker down never breaks the page |
| D16 | React gets a **`jobs`** module (Administration group). It refreshes by **polling** while visible (5 s); realtime push is a later step | Simple first; the SignalR path exists when needed |
| D17 | Pilot job: **`sales.messaging.purge`**: delete processed `OUTBOX_MESSAGES` and old `INBOX_MESSAGES` rows in batches. Nothing deletes them today. A **`<service>.jobs.history-purge`** job for `JOB_RUNS` ships with `BB.Jobs` | A real, batched, recurring, safe job in the service schema; exercises progress, retries and the UI |
| D18 | Existing `BackgroundService`s (`AuditRetentionJob`, `SnapshotReconciler`, outbox publishers, consumers) stay as they are | Platform services are not business services; moving them is a separate decision (§15) |

---

## 2. Where we start from

- Business services: `Sales`, `Inventory`, `Payments` (`backend/Services/<Service>/src/<Service>.{Api,Application,Contracts,Domain,Infrastructure}`), .NET 10, EF Core with `Oracle.EntityFrameworkCore`, Oracle 23ai (`FREEPDB1` locally).
- Each service has its own Oracle user/schema; the connection uses the **schema owner** (`User Id=SALES`), so the owner can create the `HF_` objects. Production privileges are in §15.
- `Sales.Api --migrate` runs the EF migrations as a Helm pre-install/pre-upgrade Job (round-2 A-09); pods migrate only in Development.
- `SalesDbContext` already applies building-block entity configurations (`InboxMessageConfiguration`, `OutboxMessageConfiguration`, `OutboxLockConfiguration`, `IdempotencyRecordConfiguration`).
- `AddSalesInfrastructure` registers persistence **and** hosted services (Kafka consumer, outbox publisher, cache starter). The worker needs persistence without the Kafka consumers (§6).
- `BB.Application.Jobs.IJobLock` (round-3 A-02): one pod at a time per job name, Oracle-backed.
- `BB.Observability.BackgroundRun` (LOGGING-PLAN §7): its own trace, `labels.job`, and one error log with an error id per failure.
- Permissions: each API declares a manifest (`SalesPermissions.Declare`), published to `authz.permission-manifests.v1` with **key = service name**; checks come from the Kafka snapshot cache (`Platform.Authorization.Client`).
- `Web.Bff` is a YARP gateway: `/api/sales/{**}` → cluster `sales` with `PathRemovePrefix /api/sales`. Its only native endpoints today are auth and client errors.
- Frontend: modules under `frontend/src/modules/<name>` (generated with `npm run generate:module`), registered in `src/app/modules.ts`; API clients generated by orval from each service's OpenAPI document through the BFF.
- Helm: shared chart `backend/deploy/helm/platform-service`, one values file per deployable (`Services/Sales/deploy/helm/values.yaml`).
- Nothing deletes processed outbox or inbox rows today (pilot job, D17).

---

## 3. Architecture

```
 Browser (React, module "jobs")
    │  /api/jobs/overview                      /api/jobs/sales/...          /api/jobs/inventory/...
    ▼                                               │                              │
 Web.Bff ── GET /api/jobs/overview ──fan-out──┐     │ YARP                         │ YARP
    │                                         ▼     ▼                              ▼
    │                                   ┌──────────────────────┐        ┌──────────────────────┐
    │  /api/sales/...                   │ Sales.Worker (N pods) │        │ Inventory.Worker     │
    ▼                                   │  Management API       │        │  (same shape)        │
 Sales.Api (N pods)                     │  Hangfire Server      │        └──────────┬───────────┘
    │  business endpoints               │  JobDispatcher        │                   │
    │  Kafka consumers                  │  Outbox publisher     │                   ▼
    │  JOB_REQUESTS (later, D14) ──────►│  JOB_REQUESTS pump    │             INVENTORY schema
    │                                   └──────────┬────────────┘             (HF_*, JOB_*, ...)
    ▼                                              ▼
 SALES schema: CUSTOMERS, ..., OUTBOX_MESSAGES, INBOX_MESSAGES, JOB_RUNS, JOB_RUN_EVENTS, JOB_SCHEDULES, HF_*
```

Flow of one run:

1. A trigger creates a Hangfire job: a recurring schedule fires, an operator presses **Run now** (or **Run at**), or (later) the API wrote a `JOB_REQUESTS` row.
2. Every Hangfire job is `JobDispatcher.RunAsync(definitionId, inputJson, PerformContext, CancellationToken)`.
3. The dispatcher opens a DI scope, starts a `BackgroundRun` (`labels.job = definitionId`), takes the per-definition lock when the definition forbids overlap, deserializes the input, and calls `IJob<TInput>.ExecuteAsync`.
4. The job calls a use case of `Sales.Application` (same handlers, `IUnitOfWork`, outbox, audit and cache invalidation as the API).
5. A Hangfire state filter writes every state change to `JOB_RUNS` / `JOB_RUN_EVENTS`; the job reports progress through `JobContext`.
6. On failure the dispatcher logs once with an error id, stores the error id and a sanitized message on the run, and rethrows so Hangfire applies the retry policy.

---

## 4. Oracle storage and the Hangfire provider

### Configuration (section `Jobs:Storage` in each worker)

| Setting | Value |
|---|---|
| Connection string | The service's own (`ConnectionStrings:SalesDb`) |
| `SchemaName` | `SALES` / `INVENTORY` (from config, upper case) |
| `TablePrefix` | `HF_` (fixed in `BB.Jobs`, not configurable per service) |
| `PrepareSchemaIfNecessary` | `false` everywhere; objects are created by `--migrate` (Development may run `--migrate` at start, like the API) through `OracleSchemaManager.EnsureSchemaCreated(connection, "HF_", schema, timeout)` |
| Job expiration (Hangfire's own) | 7 days (`Jobs:Storage:JobExpiration`); our history in `JOB_RUNS` is kept longer (§7) |
| `InvisibilityTimeout` | **5 min** (provider default 30 min): how long a job fetched by a killed pod stays invisible before another pod runs it again (J1) |
| `SlidingInvisibilityTimeout` | **1 min** (default 5 min): heartbeat that renews the fetch of a running job; must stay well below `InvisibilityTimeout` |
| `DistributedLockTimeout` | **1 min** (default 10 min): the **lease** of a lock (renewed every third of it), not the wait. A lock held by a killed pod (including Hangfire's own scheduler locks) frees after at most this time |
| `QueuePollInterval` | 5 s (default 15 s): each idle worker thread runs one fetch block per interval |
| Server options | `WorkerCount` 5, `SchedulePollingInterval` 5 s, `CancellationCheckInterval` 5 s (default), `ShutdownTimeout` 30 s (§12) |

### J1 spike: what must be proven on Oracle 23ai before anything else is built

1. Install creates **all** objects in the configured schema with the `HF_` prefix, and nothing in any other schema (check `ALL_OBJECTS` by owner).
2. Two schemas (`SALES`, `INVENTORY`) in one database with the same prefix do not see each other's jobs, servers, locks or recurring jobs.
3. Two worker processes on one schema: a fire-and-forget job runs **once**; a recurring job registered by both with the same ID fires **once** per occurrence.
4. Distributed locks work and are released when a process is killed (kill -9 during a run: the job is requeued after the invisibility timeout and runs again on the other process).
5. Delayed jobs, retries with back-off, requeue of a failed job, delete of a scheduled job.
6. Cancellation: a job deleted while processing receives a cancelled `CancellationToken`.
7. Throughput sanity: 1,000 small jobs with 2 servers × 5 workers; no deadlocks or ORA errors in the logs; note polling-induced load on Oracle.
8. The package's license, target frameworks, dependencies (no vulnerable `Oracle.ManagedDataAccess.Core` pulled in over our pinned version), source availability and last release date.
9. How the provider upgrades its own schema between versions (script, or `PrepareSchemaIfNecessary` once in `--migrate`).

The spike is a throwaway console or test project (`backend/Tests/BB.Jobs.Spike`, not merged) plus a short results section in this document. **Exit:** provider pinned in `Directory.Packages.props`, or the fallback is chosen.

### Fallback (if the spike fails)

In order of preference: (a) another Hangfire Oracle provider that passes the same list (e.g. `fsbflavio/Hangfire.Oracle`); (b) fork the chosen provider into the repository (`BB.Jobs.OracleStorage`) and fix what fails; (c) replace the engine with **Quartz.NET** (first-party Oracle ADO job store, `TablePrefix` supported). Thanks to D6/D7 the management API, BFF and React stay unchanged in every case; only `BB.Jobs` internals change.

**J1 outcome: (b).** No acceptable provider for (a) exists (see D5); the DevDad fork needed a one-line fix and then passed everything.

---

## 5. BB.Jobs (new building block)

`backend/BuildingBlocks/BB.Jobs/` (+ `backend/Tests/BB.Jobs.Tests/`). References Hangfire, `BB.Jobs.OracleStorage` (the vendored provider, D5: its own project next to `BB.Jobs`, references `Hangfire.Core`, `Dapper`, `Oracle.ManagedDataAccess.Core`; keeps upstream's `LICENSE` and a `README.md` naming the upstream commit and every local change), `BB.Application`, `BB.Infrastructure`, `BB.Observability`, `BB.Web`, `Platform.Authorization.Client`, `Platform.Audit.Client`.

| Folder | Content |
|---|---|
| `Definitions/` | `IJob<TInput>`, `JobDefinition` (ID, names en/ar, description en/ar, input type, kind, default cron + time zone, retries, `AllowConcurrent`, timeout, queue), `JobDefinitionRegistry`, `services.AddJob<TJob, TInput>(...)` |
| `Execution/` | `JobDispatcher` (the one method Hangfire stores), `JobContext` (run ID, definition ID, trigger, attempt, operation ID, `ReportProgressAsync`), retry filter that applies the definition's retry count |
| `Scheduling/` | `RecurringJobRegistrar` (hosted service at start: `AddOrUpdate` every recurring definition that is not paused, `RemoveIfExists` for paused ones and for `HF_` recurring jobs whose ID is no longer defined), `IJobScheduler` (run now, run at, requeue, cancel) |
| `History/` | EF entities and configurations `JobRun`, `JobRunEvent`, `JobSchedule`; `JobHistoryStateFilter` (Hangfire `IApplyStateFilter` → `JOB_RUNS` / `JOB_RUN_EVENTS`); `JobHistoryPurgeJob` (`<service>.jobs.history-purge`) |
| `Requests/` (later, D14) | `JobRequest` entity + configuration, `IJobRequests.Add(...)` for the API side, `JobRequestPump` hosted service for the worker side |
| `Management/` | `MapJobManagementEndpoints(serviceName, viewPermission, managePermission)`: every route of §8, DTOs, state mapping, idempotency on POSTs (`BB.Web` `WithIdempotency`), audit of operator actions |
| `Hosting/` | `builder.AddPlatformJobs<TDbContext>(serviceName, configure)`: Hangfire with the Oracle storage, server options, filters, registry, history, metrics, readiness; `--migrate` support for the `HF_` objects |
| `Metrics/` | Prometheus instruments (§12) |

A worker's `Program.cs` should look like this (shape, not final code):

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformObservability("sales-worker");
builder.Services.AddServiceApiDocs("Sales jobs", "...");
builder.Services.AddSalesApplication();
builder.Services.AddSalesPersistence(builder.Configuration);           // no Kafka consumers (§6)
builder.Services.AddPlatformAuthentication(builder.Configuration);
builder.Services.AddPlatformAuthorization(builder.Configuration);       // enforce only, no manifest (D13)
builder.AddPlatformJobs<SalesDbContext>("sales", jobs => jobs
    .Add<PurgeMessagesJob, PurgeMessagesInput>(SalesJobs.PurgeMessages));

var app = builder.Build();
if (args.Contains("--migrate")) { await app.Services.MigrateJobStorageAsync(); return; }
app.UsePlatformObservability();
app.UseGatewayForwardedHeaders();
app.MapServiceApiDocs("Sales jobs");
app.UsePlatformAuthentication();
app.MapGet("/health", ...).AllowAnonymous();
app.MapPlatformReadiness();
app.MapJobManagementEndpoints("sales", SalesPermissions.JobsView, SalesPermissions.JobsManage);
app.VerifyEveryEndpointRequiresAPermission();
app.Run();
```

Architecture tests (`Solution.ArchitectureTests`): only `BB.Jobs`, `BB.Jobs.OracleStorage` and `*.Worker` may reference Hangfire; `*.Api`, `*.Application` and `*.Domain` must not.

---

## 6. The worker project

```
backend/Services/Sales/
  src/Sales.Worker/
    Sales.Worker.csproj        (Microsoft.NET.Sdk.Web; refs Sales.Application, Sales.Infrastructure, BB.Jobs)
    Program.cs
    Jobs/
      SalesJobs.cs             (definition constants: IDs, names, default schedules)
      PurgeMessagesJob.cs      (IJob<PurgeMessagesInput> → calls the use case)
    Properties/launchSettings.json   (http://localhost:5088)
    appsettings.json / appsettings.Development.json
  deploy/
    Dockerfile.worker
    helm/values.worker.yaml
  tests/Sales.Worker.Tests/    (job wiring, input mapping; the use case itself is tested in Sales.Application.Tests)
```

Rules:

- **Business logic is in `Sales.Application`.** Example for the pilot: `Sales.Application/Features/Maintenance/Commands/PurgeMessages/` (command + handler + validator) using a port implemented in `Sales.Infrastructure` (batched `ExecuteDeleteAsync` on `OUTBOX_MESSAGES` where `ProcessedAtUtc < cutoff`, and on `INBOX_MESSAGES` where `HandledAtUtc < cutoff`). Because the purge is identical in every service, the port implementation can live in `BB.Messaging` and each service's handler stays one line; the job and its definition stay per service.
- **Split `AddSalesInfrastructure`** into `AddSalesPersistence` (DbContext + interceptors, repositories, read stores, caching, clock, idempotency store, outbox **publisher**, audit client) and the API-only part (Kafka messaging and consumers). `Sales.Api` calls both; `Sales.Worker` calls only `AddSalesPersistence`. Same split in Inventory.
- `SalesPermissions` moves from `Sales.Api/Permissions` to a place both hosts can reference (`Sales.Application/Permissions` or `Sales.Contracts`); only the API calls `Declare` (D13). Same for realtime topic declarations: the worker writes realtime messages through the outbox but does not publish the topics manifest.
- `Sales.slnf` and `Company.sln` include `Sales.Worker` and its tests.

---

## 7. Job definitions, runs and progress

### Definition

| Field | Example | Notes |
|---|---|---|
| `Id` | `sales.messaging.purge` | Lower case, dot separated, starts with the service name. **Never renamed** once released (stored in runs and schedules) |
| `Name` / `NameAr`, `Description` / `DescriptionAr` | "Purge processed messages" / "حذف الرسائل المعالجة" | Shown in the UI |
| `Input` | `record PurgeMessagesInput(int OlderThanDays = 7, int BatchSize = 1000)` | Serialized as JSON; compatibility rules of EVENT-COMPATIBILITY.md apply (add optional fields only) |
| `Kind` | `Recurring` or `OnDemand` | A recurring definition can also be run on demand |
| `Cron`, `TimeZone` | `0 2 * * *`, `UTC` | Default from code, overridable per environment in `Jobs:Definitions:<id>:Cron` / `:TimeZone`; default time zone `Jobs:TimeZone` (UTC) |
| `Retries` | 3 | Hangfire `AutomaticRetry` per definition; after the last attempt the run stays **Failed** |
| `AllowConcurrent` | `false` | When false, the dispatcher runs through `IJobLock` with the definition ID; a run that finds it held ends as **Skipped** |
| `Timeout` | 30 min | The dispatcher cancels the token after it; the run fails with a timeout reason |
| `Queue` | `default` | `critical` reserved; each worker processes `critical, default` |
| `ManualRun` | `true` | Whether operators may run it now / at a time |

### Run identity and states

- **Run ID** = the Hangfire job ID (string). In React the identity is the pair **(service, runId)**.
- **Operation ID** (GUID) is created when the run is created and kept across retries and requeues; handlers that need exactly-once business effects use it as their idempotency key.
- Trigger: `Recurring`, `Manual`, `Scheduled` (manual with a future time), `Requested` (API, D14), `Retry` (manual requeue).

| Our state | Hangfire state |
|---|---|
| `Scheduled` | Scheduled |
| `Queued` | Enqueued, Awaiting |
| `Running` | Processing |
| `Succeeded` | Succeeded |
| `Skipped` | Succeeded with the "skipped: already running" result |
| `Failed` | Failed |
| `Cancelled` | Deleted |

### Tables (service schema, EF migrations of the service)

`JOB_RUNS`: `RUN_ID` (PK, varchar2 64), `DEFINITION_ID`, `TRIGGER`, `STATE`, `OPERATION_ID`, `INPUT_JSON` (≤ 4,000 chars, never secrets), `REQUESTED_BY` (user ID or null), `CREATED_AT_UTC`, `SCHEDULED_FOR_UTC`, `STARTED_AT_UTC`, `FINISHED_AT_UTC`, `ATTEMPT`, `SERVER_NAME`, `PROGRESS_STEP`, `PROGRESS_DONE`, `PROGRESS_TOTAL`, `PROGRESS_AT_UTC`, `ERROR_ID`, `ERROR_MESSAGE` (sanitized, ≤ 1,000), `TRACE_ID`, `UPDATED_AT_UTC`. Indexes: `(DEFINITION_ID, CREATED_AT_UTC)`, `(STATE, CREATED_AT_UTC)`.

`JOB_RUN_EVENTS`: `ID`, `RUN_ID`, `AT_UTC`, `STATE`, `ATTEMPT`, `REASON`, `ERROR_ID`. One row per state change (the attempt history in the UI).

`JOB_SCHEDULES`: `DEFINITION_ID` (PK), `PAUSED`, `CHANGED_BY`, `CHANGED_AT_UTC`.

Writes come from `JobHistoryStateFilter` after Hangfire applies a state. It is not in Hangfire's transaction, but both live in the same database, so an Oracle outage stops both; a failed history write is logged with an error id and retried once.

Retention: `JOB_RUNS` / `JOB_RUN_EVENTS` older than `Jobs:History:Days` (90) are deleted by `<service>.jobs.history-purge` (daily, batched).

### Progress

`await context.ReportProgressAsync(step: "outbox", done: 4000, total: 12000)`: updates the run row at most every 2 s (and always at the end of a batch). `total` is optional; the UI shows a bar when it is known and a counter otherwise. Resumable jobs commit their checkpoint together with the batch's business changes (same `IUnitOfWork`).

---

## 8. Management API (every worker)

All routes are under **`/jobs/{service}`** in the worker (the BFF forwards `/api/jobs/sales/...` → `/jobs/sales/...`). A request whose `{service}` is not the worker's own name gets 404. One OpenAPI document describes them all, so one generated TS client serves every service. Errors are RFC 7807 problem details.

| Route | Permission | Behaviour |
|---|---|---|
| `GET /jobs/{service}/summary` | View | Counts: running, queued, scheduled, failed (current), succeeded and failed in the last 24 h; live Hangfire servers; `observedAtUtc` |
| `GET /jobs/{service}/definitions` | View | Every definition: ID, names, description, kind, cron, time zone, paused, next run, last run (ID, state, finished at), input fields (name, type, default, required), and the actions the caller may take |
| `GET /jobs/{service}/definitions/{id}` | View | One definition with the same fields |
| `POST /jobs/{service}/definitions/{id}/runs` | Manage | Body `{ input?, runAtUtc? }`. Validates the input against the definition. **202** `{ runId, statusUrl }`. Requires `Idempotency-Key` (same key → same run) |
| `POST /jobs/{service}/definitions/{id}/pause` / `resume` | Manage | Recurring only (409 otherwise). 204 |
| `GET /jobs/{service}/runs` | View | Paging (`page`, `pageSize` ≤ 100) and filters `definitionId`, `state` (multi), `fromUtc`, `toUtc`, `trigger`. Newest first |
| `GET /jobs/{service}/runs/{runId}` | View | Run row + events (attempt history) + progress + `errorId` / sanitized message / `traceId`. Never a stack trace |
| `POST /jobs/{service}/runs/{runId}/retry` | Manage | Failed or Cancelled only (409 otherwise): Hangfire requeue; same run ID and operation ID. 202. `Idempotency-Key` required |
| `POST /jobs/{service}/runs/{runId}/cancel` | Manage | Scheduled, Queued or Running (409 otherwise). A running job gets its token cancelled and stops at its next check. 202 |

Not in v1: change a cron, delete history, bulk actions (§15).

---

## 9. Web.Bff

### Routes (`ReverseProxy` in appsettings)

Per worker, the same three routes as every service:

| Route | Match | Cluster | Transform |
|---|---|---|---|
| `jobs-sales` | `/api/jobs/sales/{**catch-all}` | `sales-worker` | `PathRemovePrefix /api` |
| `jobs-sales-openapi` | `/api/jobs/sales/openapi/{**catch-all}` | `sales-worker` | `PathRemovePrefix /api/jobs/sales` |
| `jobs-sales-swagger` (Development) | `/api/jobs/sales/swagger/{**catch-all}` | `sales-worker` | `PathRemovePrefix /api/jobs/sales` |

Clusters: `sales-worker` → `http://sales-worker:8080/` (Development: `http://localhost:5088/`). Add "Sales jobs" to the gateway Swagger UI.

### Overview endpoint (BFF-native)

`GET /api/jobs/overview` (`Web.Bff/Jobs/JobsOverviewEndpoints.cs`):

- Config `Jobs:Workers`: list of `{ Service, Cluster, ViewPermission, Name, NameAr }`.
- Keeps only the services whose `ViewPermission` the user has (the BFF already holds the permission snapshot).
- Calls `GET /jobs/{service}/summary` on every remaining worker **concurrently**, with the user's access token (the same token the proxy attaches), a 3 s timeout each, and the platform resilience defaults.
- Returns `[{ service, name, nameAr, status: "ok" | "unavailable", summary? }]`. A failed or slow worker is `unavailable` with no exception to the browser; it is logged at Warning.
- Also used by the frontend to know which services have jobs (no hard-coded list in React).

---

## 10. Frontend: the Jobs module

`frontend/src/modules/jobs` (via `npm run generate:module`), placed in the **Administration** group after Audit. Orval: one `jobs` client from `${bffUrl}/api/jobs/sales/openapi/v1.json` (paths `/jobs/{service}/...`, base URL `/api`), plus a small hand-written hook for `/api/jobs/overview`.

| Screen | Route | Content |
|---|---|---|
| Overview | `/jobs` | One card per visible service: running, queued, failed now, failed/succeeded in 24 h, servers; an **Unavailable** badge when the worker did not answer. Click → service page |
| Service | `/jobs/:service` | Tabs **Definitions** and **Runs** |
| Definitions tab | | Table: name, kind, schedule (cron in words + time zone), next run, last run state, paused. Actions (Manage only): **Run now**, **Run at…**, **Pause**/**Resume**. "Run" opens a form built from the definition's input fields |
| Runs tab | | Table with filters (definition, state, trigger, time range), paging, state chips, progress bar |
| Run details | `/jobs/:service/runs/:runId` | State timeline (events and attempts), progress, input, requested by, error message with a copyable **error id** (and trace id), actions **Retry** / **Cancel** when allowed |

- Polling with React Query `refetchInterval: 5000` only while the tab is visible; details poll only while the run is not final.
- Buttons hidden without `<Service>.Jobs.Manage`; the server still enforces it.
- Every POST sends an `Idempotency-Key` generated once per user action.
- All text in English and Arabic (RTL), as the other modules.

---

## 11. Security, permissions and audit

- Permissions per service, declared by the API (D13): `Sales.Jobs.View` ("View background jobs" / "عرض المهام الخلفية"), `Sales.Jobs.Manage` ("Manage background jobs" / "إدارة المهام الخلفية"); same for Inventory.
- The worker authenticates every request (`AddPlatformAuthentication`) and checks the permission per endpoint; `VerifyEveryEndpointRequiresAPermission()` runs at start.
- The worker is reachable only inside the cluster (no ingress); the browser reaches it only through `Web.Bff`.
- Operator actions (run, run at, pause, resume, retry, cancel) are audited through `Platform.Audit.Client` (actor, service, definition, run ID, action, outcome), in the same outbox transaction as the `JOB_SCHEDULES` change where there is one.
- Job input is validated against the definition (type, range) before anything is enqueued. Inputs and error messages shown to users never contain secrets or stack traces; full details are in the logs under the error id.
- Jobs run without a user. When a run was started by an operator, `REQUESTED_BY` is recorded; the job's business writes are attributed to a system actor `job:<definitionId>` (audit `ActorType = System`).

---

## 12. Many pods, upgrades and failure behaviour

| Topic | Rule |
|---|---|
| Replicas | 2+ per worker. Hangfire distributes work through the storage; every replica registers the same recurring IDs (idempotent `AddOrUpdate`) |
| Overlap | `AllowConcurrent = false` (default for recurring) → `IJobLock` per definition ID; the second run ends as **Skipped** |
| At-least-once | A pod killed mid-run → the job is picked up again after Hangfire's invisibility timeout. Jobs must be idempotent: batches with checkpoints, business effects keyed by the operation ID |
| Shutdown | `ShutdownTimeout` 30 s; Kubernetes `terminationGracePeriodSeconds` 45 s; jobs check the token between batches |
| Rolling upgrade | Storage holds only `JobDispatcher.RunAsync(string, string, ...)` (D7). Definition IDs are never renamed; a removed definition makes its queued runs fail with "unknown definition" (no retry); input changes are additive |
| Oracle down | Readiness fails (`AddPlatformDatabaseReadiness`); Hangfire stops fetching; nothing is lost |
| Worker down | The API keeps working; the overview shows the service as unavailable; recurring occurrences missed while every replica was down run once when one comes back (Hangfire's misfire behaviour; documented per job if a job must not catch up) |
| Logs | Every run is a `BackgroundRun`: own trace, `labels.job = <definitionId>`, `labels.job_run_id`, one error log with an error id per failure |
| Metrics | `jobs_runs_total{service,definition,outcome}`, `jobs_run_duration_seconds{service,definition}`, `jobs_queued{service}`, `jobs_failed_current{service}`, `jobs_servers{service}`; Grafana panel and alerts in METRICS.md ("failed runs > 0 for 15 min", "no live server for 5 min", "recurring job did not succeed in 2 × its interval") |

---

## 13. Deployment and local run

- **Image:** `Services/Sales/deploy/Dockerfile.worker` (same base and user as the API's Dockerfile).
- **Helm:** a second release of the shared chart: `helm upgrade --install sales-worker deploy/helm/platform-service -f Services/Sales/deploy/helm/values.worker.yaml`. `migrations.enabled: true` runs `Sales.Worker --migrate` as its pre-install/pre-upgrade Job (the `HF_` objects); no ingress; same secrets as the API for the connection string, Redis and Kafka (outbox publisher). The API release still runs the EF migrations, which now include `JOB_*` and must run first (§15 for ordering).
- **docker-compose.multipod.yml:** `sales-worker` with 2 replicas, same environment as `sales-api`.
- **Local:** `Sales.Worker` on `http://localhost:5088` (`Inventory.Worker` on `http://localhost:5072`); BFF `appsettings.Development.json` clusters point there; HOW-TO-RUN.md and README updated; architecture diagram gets the workers.
- **CI:** builds and tests the new projects (they are in `Company.sln`).

---

## 14. Phases and deliverables

Each phase ends with build + tests green, an "As built" section added under the phase in this document, and a commit on `feature/background-jobs`.

### Phase J0: This plan

Done when this document is reviewed and committed.

### Phase J1: Provider spike

- The checklist of §4 on the local Oracle 23ai with `SALES` and `INVENTORY`.
- **Done when:** results recorded in this document; provider and version pinned in `Directory.Packages.props` (or the fallback chosen and this plan updated).

#### As built (phase J1, 2026-12-10)

Spike: a throwaway console app (`backend/Tests/BB.Jobs.Spike`, never committed, deleted) that started Hangfire servers as
separate processes on the local Oracle 23ai Free (`FREEPDB1`) with `SchemaName` = `SALES` / `INVENTORY`, `TablePrefix`
= `HF_`, and drove every scenario from an orchestrator process. Spike settings: `QueuePollInterval` 1 s,
`InvisibilityTimeout` 45 s, `SlidingInvisibilityTimeout` 10 s, `DistributedLockTimeout` 30 s, `SchedulePollingInterval`
1 s, `CancellationCheckInterval` 1 s, 5 workers per server. All `HF_` objects were dropped afterwards, so J2 starts from
`HF_`-free schemas.

**Run 1, published `DevDad.Hangfire.Oracle` 1.0.4: fails.** Install, schema placement, isolation, fire-and-forget all
passed, but `OracleStorageConnection.GetFirstByLowestScoreFromSet` binds `:from` and `:to`, which are Oracle reserved
words: **ORA-01745 on every call** (reproduced with plain ODP.NET; `:fromScore`/`:toScore` work). Hangfire 1.8 calls that
method on every poll of the **DelayedJobScheduler** and the **RecurringJobScheduler** (the provider does not offer the
batched variant), so no delayed job, no retry and no recurring job is ever enqueued. Still present on upstream `main`
(2026-11-21). Item 5 and the recurring part of item 3 fail.

**Run 2, the same v1.0.4 source compiled inside the spike with the one-line fix: every item passes.**

| §4 item | Result (run 2, fixed source) |
|---|---|
| 1. Objects only in the configured schema, `HF_` prefix | **Pass.** 11 tables, 9 sequences, 31 indexes per schema, all with `HF_` in the name (indexes and constraints are `PK_HF_*`, `IX_HF_*`, `UX_HF_*`, so they *contain* `HF_` rather than start with it), plus 7 system LOB segments (`SYS_LOB*`/`SYS_IL*`) for the NCLOB columns. Nothing created in any other owner (`ALL_OBJECTS` by creation time) |
| 2. Two schemas isolated | **Pass.** Job 1 in `SALES` and job 1 in `INVENTORY` ran only on their own schema's server; `Servers()` and recurring jobs listed per schema only; the same lock name held in `SALES` did not block `INVENTORY`, but did block a second `SALES` owner |
| 3. Two processes, one schema | **Pass.** 50 fire-and-forget jobs ran 50 times (25/25 across the two processes, no duplicates). A recurring job (`*/10 * * * * *`) registered by both processes: 7 occurrences in 72 s, one job per occurrence, each run once |
| 4. Locks and kill -9 | **Pass.** A held lock blocks other owners; after the holder process was killed the lock was acquired 26.5 s later (lease 30 s). A job running on a killed process was picked up by the other process 43 s after the kill (`InvisibilityTimeout` 45 s) and succeeded; recurring kept firing on the survivor (max gap 30 s = the lease of Hangfire's scheduler lock). A 70 s job was **not** duplicated although it ran longer than the 45 s invisibility timeout (sliding renewal works) |
| 5. Delayed, retries, requeue, delete | **Pass.** Scheduled +8 s ran after 8.3 s; `AutomaticRetry(Attempts = 2)` gave 3 attempts then `Failed`; `Requeue()` of a failed job ran it again with the same job ID → `Succeeded`; a deleted scheduled job never ran (`Deleted`) |
| 6. Cancellation on delete | **Pass.** `Delete()` of a processing job cancelled its `CancellationToken` 0.1 s later (watcher interval 1 s); state `Deleted`, not restarted elsewhere |
| 7. 1,000 jobs, 2 servers × 5 workers | **Pass.** Enqueue of 1,000 (4 client threads) 9.4 s; all executed 15 s after the first enqueue (~69 jobs/s), 515/485 per server, no duplicates. Server logs: **no ORA- errors, no deadlocks**; the only WARN/ERROR lines were the intentionally failing jobs. Polling load was not measured inside Oracle (the schema users have no `V$` access); by construction each idle worker thread runs one `SELECT ... FOR UPDATE SKIP LOCKED` block per `QueuePollInterval`, each server one delayed and one recurring poll per `SchedulePollingInterval`, plus a heartbeat (30 s), counter aggregation (5 min) and expired-record cleanup (30 min, under a lock) |
| 8. License, frameworks, dependencies, source, release | MIT; `net8.0` + `net10.0`; Oracle 19c+. Depends on `Hangfire.Core` ≥ 1.8.24, `Oracle.ManagedDataAccess.Core` ≥ 23.26.300 (resolves to our pinned **23.26.400**), `Dapper` 2.1.79, `Newtonsoft.Json` 13.0.3; with our central pins `System.Security.Cryptography.Pkcs` resolves to 10.0.16; `dotnet list package --vulnerable` clean. Source on GitHub (`wouternijenhuis/Hangfire.Storage.Oracle`), single maintainer, 1.0.4 released 2026-08-27, last push 2026-12-01. One open issue (#11, schema split on 1.0.3, fixed in 1.0.4: install worked here) |
| 9. Schema install and upgrade | Versioned and idempotent: `OracleSchemaManager.EnsureSchemaCreated(connection, prefix, schema, timeout)` (public; also what `PrepareSchemaIfNecessary` calls) creates what is missing, migrates a 1.0.3 schema in place, records version **2** in `HF_HASH` (`schema:version`) and verifies the result (0.5–0.8 s first time, 0.4 s when present). `OracleSchemaManager.TablesExist(...)` and `GetSchemaVersion(...)` exist for readiness checks. Upstream's upgrade rule: stop the workers, run one instance with the install, then start the rest, which is exactly `Sales.Worker --migrate` as a pre-upgrade Job. `DropSchema` and `Uninstall.sql` delete data: never use them as a rollback |

Versions pinned in `backend/Directory.Packages.props` (not referenced by any project yet): `Hangfire.Core` 1.8.25,
`Hangfire.AspNetCore` 1.8.25 (released 2026-08-28; the spike ran on Hangfire.Core 1.8.25), `Dapper` 2.1.79 (for
`BB.Jobs.OracleStorage`). `DevDad.Hangfire.Oracle` is **not** pinned.

What J2 must know:

- **Create `BB.Jobs.OracleStorage`** from DevDad tag `v1.0.4` (commit `6cb2b8c`) with the fix (see §14 J2), and add a regression test for it.
- **Timeouts:** the defaults (`InvisibilityTimeout` 30 min, `DistributedLockTimeout` 10 min) mean a pod killed mid-run delays its job by up to 30 min, and a scheduler lock held by a killed pod blocks delayed and recurring scheduling for up to 10 min. Use the values in §4 "Configuration". `DistributedLockTimeout` is the lease, not the wait; the wait is what Hangfire passes to `AcquireDistributedLock`.
- **Missing tables:** with `PrepareSchemaIfNecessary = false` and no `HF_` tables the storage constructs fine and fails at first use with ORA-00942. The worker's readiness should check `OracleSchemaManager.TablesExist` and the schema version.
- **Session schema and pool:** on every connection open the provider runs `ALTER SESSION SET CURRENT_SCHEMA = <SchemaName>`. Keep `SchemaName` equal to the connecting user (our case) so the session change is a no-op. It also adds pool settings to the connection string when absent (`Min Pool Size` 5, `Max Pool Size` 100, `Connection Lifetime` 120 s, statement cache 50). That makes it a separate ODP.NET pool from EF's, with ≥ 5 idle sessions per worker pod: set them explicitly in `Jobs:Storage`.
- Serializer: `SetDataCompatibilityLevel(Version_180)`, `UseSimpleAssemblyNameTypeSerializer()`, `UseRecommendedSerializerSettings()` worked. Job IDs are numbers from `HF_JOB_SEQ` (strings in Hangfire's API), so the same run ID can exist in two services, as §7 already assumes ((service, runId)).
- Cron with seconds (6 fields) works; the production definitions use 5 fields.
- Hangfire logging went to the console for the spike; J2 should bridge Hangfire's `LogProvider` to `Microsoft.Extensions.Logging` (`Hangfire.AspNetCore` does this through `AddHangfire`).

### Phase J2: BB.Jobs core

- `BB.Jobs.OracleStorage` project: copy `src/Hangfire.Oracle.Core/**` and `Scripts/*.sql` (embedded, logical names `Hangfire.Oracle.Core.Scripts.Install.sql` / `Uninstall.sql`) from DevDad tag `v1.0.4` (commit `6cb2b8c`), apply the J1 fix, keep `LICENSE`; add a regression test that calls `GetFirstByLowestScoreFromSet` against Oracle.
- `BB.Jobs` project: hosting (`AddPlatformJobs<TDbContext>`), Oracle storage options, `--migrate` of the `HF_` objects, definitions and registry, `JobDispatcher`, retry filter, overlap lock, `RecurringJobRegistrar`, `JobContext` and progress, history entities + state filter, history purge job, logs and metrics.
- `BB.Jobs.Tests`: dispatcher (unknown definition, input errors, skipped on lock, timeout, failure with error id), registrar (paused, removed definitions), state mapping. Integration tests against Oracle where the other building blocks have them.
- Architecture test: Hangfire referenced only by `BB.Jobs` and `*.Worker`.
- **Done when:** a test host runs a recurring, a delayed and a fire-and-forget job end to end on Oracle and `JOB_RUNS` shows them.

### Phase J3: Sales.Worker and the pilot job

- Split `AddSalesInfrastructure` (§6); move `SalesPermissions` and add `Sales.Jobs.View` / `Sales.Jobs.Manage` to the manifest.
- EF migration in Sales for `JOB_RUNS`, `JOB_RUN_EVENTS`, `JOB_SCHEDULES`.
- `PurgeMessages` use case in `Sales.Application` (+ tests) and the purge port; `sales.messaging.purge` job (daily 02:00 UTC); `sales.jobs.history-purge`.
- `Sales.Worker` project, Dockerfile, Helm values, compose entry, launch settings, solution and filter entries.
- **Done when:** the worker starts locally and in compose with 2 replicas, the recurring job runs once per occurrence, processed outbox/inbox rows older than the cutoff are gone, and logs/metrics show the run.

### Phase J4: Management API

- `MapJobManagementEndpoints` with every route of §8, idempotency, permission checks, audit, OpenAPI.
- Integration tests: permissions (401/403), 404 for another service, 409 rules, idempotent POSTs, paging and filters, run details without stack traces.
- **Done when:** every route works through Swagger on the worker.

### Phase J5: Web.Bff

- YARP routes and clusters for `sales-worker`; Swagger UI entry.
- `GET /api/jobs/overview` with permission filtering, concurrent calls, timeout and `unavailable`.
- `Web.Bff.Tests`: one worker slow/down → the others still returned; a user without View gets an empty list.
- **Done when:** the routes and the overview work through the BFF with a signed-in user.

### Phase J6: Frontend Jobs module

- Module, orval `jobs` client, overview, service page (definitions, runs), run details, run form from input fields, actions, polling, permissions, en/ar.
- Unit tests for the pages and the run form; browser check of: overview with one worker stopped, run now → progress → succeeded, a forced failure → retry, pause/resume, a user with View only (no buttons, POST rejected).
- **Done when:** all of the above verified in the browser through the BFF.

### Phase J7: Inventory.Worker and many-pod verification

- `Inventory.Worker` with `inventory.messaging.purge` and `inventory.jobs.history-purge`, same steps as J3; Inventory permissions; BFF routes and `Jobs:Workers` entry.
- Many-pod run in `docker-compose.multipod.yml`: 2 replicas per worker; kill a pod during a run (run resumes and the business effect happens once); rolling restart with queued and scheduled jobs; Oracle stopped and started; a worker stopped (overview shows it unavailable).
- Docs: README, HOW-TO-RUN, architecture diagram, METRICS.md.
- **Done when:** the overview shows Sales and Inventory, the checks above pass, and the results are recorded here.

---

## 15. Still open

| Item | Notes |
|---|---|
| Upstream fix of the Oracle provider | Report the ORA-01745 bug (and offer the fix) to `wouternijenhuis/Hangfire.Storage.Oracle`, with the team's OK. When a fixed release passes the J1 checklist, replace `BB.Jobs.OracleStorage` with the package. Upstream is a single maintainer: the vendored copy is also our insurance |
| Production Oracle privileges | Locally the app connects as the schema owner. If production uses a less privileged runtime user, `--migrate` must run as the owner and the runtime user needs DML on `HF_*` / `JOB_*` and access to the provider's sequences |
| Migration order in Helm | The API release (EF, `JOB_*`) must run before the worker starts. Options: worker readiness waits for the tables, or one umbrella release per service. Decide in J3 |
| `JOB_REQUESTS` (D14) | Build when the first API use case must start a job inside its transaction: EF entity in the service DbContext, `IJobRequests.Add` in Application, pump in the worker (poll 2 s, `IJobLock`, mark rows as moved) |
| First business job per service | The pilot is housekeeping (D17). Pick the first real business job for Sales, Inventory and Payments with the team |
| Changing a cron from the UI | Not in v1 (D10). Would add `CRON` / `TIME_ZONE` override columns to `JOB_SCHEDULES` and an audited endpoint |
| Realtime instead of polling | Workers write a "jobs changed" realtime message through the outbox; React invalidates queries (CACHING-REALTIME-PLAN §6). After J6 |
| Platform jobs | `AuditRetentionJob`, `SnapshotReconciler` could move to the same model (an `Audit.Worker`) later |
| Payments.Worker | When Payments has its first job |

---

## 16. Out of scope

- The Hangfire Dashboard (not deployed, not referenced).
- Hangfire Pro (batches, continuations across batches).
- Cross-service jobs or workflows (a job only touches its own service's schema; other services are reached through events or their APIs).
- Moving Kafka consumers or outbox publishing out of the APIs.
- A generic job/workflow designer in the UI.
