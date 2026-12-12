# The Company Engineering Constitution

This is the highest rule of the repository. Every person and every AI agent that writes code, tests, configuration or
documentation for Company follows it. Where another document, a comment, a habit or a model's own preference
disagrees with it, **this document wins**. The detailed rules for each layer are in the other files of
[`docs/knowledge-base/`](README.md); they apply these articles and never contradict them.

The words **MUST**, **MUST NOT**, **SHOULD** and **MAY** mean what RFC 2119 says. "Enforced by" names the test, build
setting or lint rule that fails when the article is broken; an article with no enforcement is enforced by review.

---

## Article 1. One way of doing each thing

1.1 There is one accepted way to do each kind of work in this repository: the way the reference slices do it. Before
writing anything, find the closest existing example and copy its shape:

| You are building | Copy |
|---|---|
| A business feature (CRUD, list, form) | Sales → Customers (`backend/Services/Sales`, `frontend/src/modules/sales/features/customers`) |
| A second, simpler aggregate | Inventory → Warehouses |
| Publishing an event | Inventory warehouse commands (`outbox.Enqueue…`) |
| Consuming an event | `Sales.Infrastructure/Messaging/Consumers/InventoryWarehouseEventsConsumer.cs` + `Sales.Application/IntegrationEventHandlers/Inventory/WarehouseEventsHandler.cs` |
| A synchronous service-to-service call | `Sales.Contracts/Protos` + `SalesInternalGrpcService` (gRPC through `BB.Grpc`) |
| Calling a third party | Sales tax-number verification through `Platform.Integration.Client` |
| A background job | `Sales.Worker` + `Sales.Infrastructure/Jobs/SalesJobs.cs` |
| An admin screen | `frontend/src/modules/authz-admin`, `frontend/src/modules/jobs` |

1.2 You MUST NOT introduce a new pattern, library, folder kind or framework when an existing one covers the need. A
new pattern is a decision (Article 12), not a coding choice.

1.3 You MUST NOT "improve" the style of code you are not asked to change. Consistency beats local taste.

## Article 2. Service boundaries

2.1 Every business capability belongs to exactly **one service**. A service owns its data, its rules, its
permissions, its events and its screens' API.

2.2 Every service owns **one Oracle schema** and only that schema. A service MUST NOT read or write another
service's schema, and no two services share a table.

2.3 A service MUST NOT reference another service's projects except its `*.Contracts` project or a `Platform.*.Client`
package. *Enforced by:* `<Service>.ArchitectureTests/LayerDependencyTests` (`Other_services_are_reached_only_through_their_contracts`),
`Solution.ArchitectureTests/IntegrationRulesTests`.

2.4 `BuildingBlocks/BB.*` are technical only. They MUST NOT reference a service or contain business rules.

## Article 3. How services talk

3.1 The default between services is **asynchronous Kafka through the transactional outbox** (`IOutbox`,
`BB.Messaging`). A service that needs another service's data keeps its own Kafka-fed copy (as Sales keeps warehouses).

3.2 **gRPC** (through `BB.Grpc`, service tokens, deadlines) is allowed only when the caller cannot continue without the
answer now. Chains of synchronous calls (A → B → C) MUST NOT be built without a reviewed decision.
*Enforced by:* `GrpcRulesTests` (only `BB.Grpc` creates channels; every gRPC service requires a service caller; no
gateway route reaches a gRPC port).

3.3 The browser talks only to `Web.Bff` over REST/JSON. Services are never exposed to the browser directly.

3.4 Third parties are reached **only through the Integration service** (`Platform.Integration.Client`), and reach us
only through `Integration.Gateway`. A business service MUST NOT call an external HTTP endpoint itself.

3.5 An event is published **if and only if** the change was committed: `outbox.Enqueue(...)` and
`IRealtimeNotifier.Changed(...)` are called **before** `IUnitOfWork.SaveChangesAsync`, never after and never directly
to Kafka. Consumers derive from `KafkaInboxConsumer<TDbContext>` (exactly-once by message id, `.dlq` on repeated failure).

3.6 Events are contracts. Topic names end in `.v<n>`; within a version only optional fields are added; a breaking
change gets `.v<n+1>`; every event has a baseline sample. *Enforced by:* `EventContractTests`, `KafkaDeployRulesTests`.
Full rules: [docs/EVENT-COMPATIBILITY.md](../EVENT-COMPATIBILITY.md).

## Article 4. Layers inside a service

4.1 Every service has the same layers and the same dependency direction:

```
Api ─► Application ─► Domain ─► BB.Domain
 │          │
 └─► Infrastructure ─► Application
Contracts ─► (nothing of ours)
```

| Layer | Holds | MUST NOT hold |
|---|---|---|
| `Domain` | Aggregates, value objects, strongly typed ids, `XxxErrors`, repository interfaces, domain rules | EF, HTTP, Kafka, logging, configuration |
| `Contracts` | Topic names, integration event records, `.proto` files, samples | Anything that references our code |
| `Application` | One folder per command/query with its handler, DTOs, ports (`IUnitOfWork`, `IClock`, read stores), permission constants, integration-event handlers | EF Core, `DbContext`, ASP.NET, Kafka, Redis, `BB.Web`, `BB.Messaging` |
| `Infrastructure` | `DbContext`, EF configurations, repositories, read stores, caching decorators, migrations, Kafka consumers, anti-corruption adapters | HTTP endpoints, `BB.Web` |
| `Api` | `Program.cs`, minimal-API endpoints, request records, the permission manifest, gRPC services | Business rules, data access |

*Enforced by:* `LayerDependencyTests` in each service's `ArchitectureTests` (handlers only in Application, `DbContext`
only in Infrastructure, Domain types expose no EF/HTTP types).

4.2 Business rules live in the **aggregate**. Handlers orchestrate; endpoints only bind, call the handler and map the
result. An endpoint with an `if` about business data is a defect.

## Article 5. Errors are values

5.1 Domain and application code return `Result` / `Result<T>` with typed `Error`s (`Validation`, `NotFound`,
`Conflict`, `Unprocessable`, `Unavailable`). They MUST NOT throw for an expected business outcome.

5.2 Every error has a stable code `<Aggregate>.<Field>.<Reason>` (e.g. `Customer.Email.Taken`) and, when it belongs to
an input, the field name, so the frontend can put it under that field.

5.3 HTTP answers for failures come only from `result.ToProblem()` (`BB.Web`): RFC 7807 Problem Details with `codes`
and per-field `errors`. A `Program.cs` MUST NOT set up its own problem details or exception handler.
*Enforced by:* `ObservabilityRulesTests` (`No_host_program_sets_up_problem_details_or_exception_handling_itself`).

5.4 Unexpected failures (exceptions) are not caught to be hidden. `BB.Observability` turns them into `500` with an
**error id** the user can give to support.

## Article 6. Security by default

6.1 Every endpoint requires a valid token **and** a permission (`.RequirePermission(...)`). Only health checks and
API documents are `.AllowAnonymous()`. *Enforced at startup by:* `app.VerifyEveryEndpointRequiresAPermission()` — a
service with an unprotected endpoint does not start.

6.2 Permissions are codes `<Service>.<Resource>.<Action>` (`Sales.Customers.View`, `Sales.Customers.Manage`), declared
by the service that enforces them, with English **and** Arabic names, and the same strings in the frontend.

6.3 Code MUST NOT check a role name. Code checks permissions only. Users get permissions only through roles.

6.4 The frontend's permission checks only show or hide. The API always enforces.

6.5 Fail closed: no token → `401`; no permission, unknown user or cold permission cache → `403`.

6.6 Secrets (passwords, keys, client secrets, connection strings of real environments) MUST NOT be committed,
logged, cached, returned by an API or put in a URL. Development throwaway values live only in
`appsettings.Development.json`.

6.7 The access token lives in memory in the browser, never in `localStorage`; the refresh token lives only in an
HttpOnly cookie set by `Web.Bff`.

## Article 7. Data changes are safe and traceable

7.1 One use case = one `SaveChangesAsync` = one transaction. The change, its outbox rows, its audit entries and its
realtime messages commit together.

7.2 Every aggregate a person edits in a form implements `IVersioned`; update handlers run `Concurrency.Check(...)` first,
and the row version is the EF concurrency token. A stale edit answers `409`, never a silent overwrite.

7.3 Every `Create*` / `Assign*` POST takes an `Idempotency-Key` (`.WithIdempotency()`), and the frontend sends one with
`useIdempotencyKeys()`. *Enforced by:* `IdempotencyRulesTests`.

7.4 Business entities are audited (`builder.IsAuditable(...)` in their EF configuration); secret or noisy columns are
marked `.IsNotAudited()`.

7.5 Schema changes are EF migrations of the owning service only. Migrations run in Development on start and, in every
other environment, only through `--migrate` in the Helm pre-upgrade Job. A pod in production never migrates.

7.6 Time comes from `IClock` / `TimeProvider`, stored as UTC. Code MUST NOT call `DateTime.Now` or `DateTime.UtcNow` in
Domain or Application.

## Article 8. The frontend is a set of isolated modules

8.1 Every screen lives in `frontend/src/modules/<module>/features/<feature>/` (a vertical slice), created with the
generators (`npm run generate:module`, `npm run generate:feature`), never by hand.

8.2 A module MUST NOT import another module or `src/app/`. `src/shared/` MUST NOT import a module. *Enforced by:* ESLint
boundaries (`npm run lint`).

8.3 The backend is called only through the generated orval clients, wrapped in React Query hooks in the feature's
`api/` folder. Nobody edits `src/shared/api/generated/`.

8.4 Every visible text goes through i18n, in Arabic (the default, RTL) and English. Styles use the shared tokens and
logical properties only (no `left` / `right`). *Enforced by:* stylelint.

## Article 9. Observability is part of the feature

9.1 Code logs with `ILogger<T>` and **message templates** only, never string interpolation. *Enforced by:* `CA2254` as
an error in `Directory.Build.props`. Only `BB.Observability` references Serilog or Elastic packages.

9.2 Logs MUST NOT contain request/response bodies, headers, tokens, cookies, passwords, connection strings, or personal
data beyond `user.id`.

9.3 Every host calls `AddPlatformObservability("<service>")` and `UsePlatformObservability()`.
*Enforced by:* `ObservabilityRulesTests`.

9.4 A new metric is created on a `Meter` whose name starts with `Company.`; a new alert or dashboard panel references
only metrics that exist. *Enforced by:* `MetricsDeployRulesTests`.

## Article 10. Everything ships through the same pipeline

10.1 Every deployable has a Dockerfile under its service's `deploy/` (non-root, read-only file system) and is
deployed with the one shared Helm chart `backend/deploy/helm/platform-service`, with at least two pods and a
PodDisruptionBudget. *Enforced by:* `DeployRulesTests`, `BffDeployRulesTests`.

10.2 Infrastructure is code: Kafka topics and users in `backend/deploy/kafka` **and** `backend/docker-compose.kafka.yml`,
each topic with its `.dlq` twin; alerts and dashboards in `backend/deploy/observability`. Nothing is created by hand in a
real environment. *Enforced by:* `KafkaDeployRulesTests`.

10.3 Every service is safe with many pods: no in-memory state that must be shared, no "only one pod does X" without
`IJobLock` / the outbox lock, caches invalidated through the backplane.

## Article 11. Quality gates

11.1 The build has `TreatWarningsAsErrors`, nullable reference types on, and central package versions
(`Directory.Packages.props`). A warning is a failure; you MUST NOT suppress it to make the build pass without a written
reason next to the suppression.

11.2 Work is done only when all of these pass locally:

```bash
# backend/
dotnet build Company.sln
dotnet test Company.sln
# frontend/
npm run typecheck && npm run lint && npm test && npm run build
```

11.3 Every feature ships with tests: domain/application tests for its rules, and a `<feature>.test.tsx` for its
screen. A bug fix ships with a test that failed before the fix.

11.4 You MUST NOT delete, skip or weaken a test or an architecture rule to make your change pass. If a rule is wrong,
change it by decision (Article 12) in its own commit.

## Article 12. Changing the rules

12.1 The rules change only by a written decision: a pull request that changes this knowledge base, explains why, and
updates the enforcement (test, lint rule) in the same change.

12.2 A bigger design (a new service, a new building block, a new kind of infrastructure) starts with a plan document in
`docs/<NAME>-PLAN.md`, written in English, with decisions, phases and "as built" notes, like the existing plans.

12.3 When the code and this knowledge base disagree, do not silently follow either: report the difference, and fix
whichever is wrong in the same pull request.

## Article 13. Rules for AI agents

13.1 Read [`README.md`](README.md) of this knowledge base and the layer file of the area you touch **before** writing
code. Re-read the reference slice of Article 1.1 for the kind of work you do.

13.2 Do only what was asked. Do not rename, reformat, reorganise or "clean up" code outside the task.

13.3 Never invent an API, package, configuration key, folder or permission. Look it up in the code; if it does not
exist, say so and propose it.

13.4 Never weaken security, tests, analyzers or lint rules to make something pass. Never commit secrets.

13.5 Before saying "done", run the commands of Article 11.2 for the parts you changed and report their real result,
including failures.

13.6 Write documentation, code, comments, commit messages and plans in **English**. Talk to the developer in the
language they use.

13.7 When in doubt between two ways, choose the one the reference slice uses. When there is no reference, stop and
ask.
