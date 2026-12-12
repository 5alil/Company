# 12. Recipes: step-by-step for common work

Ordered checklists that tie the layer files together. Follow them in order; each step names the file that holds the
rules for it. Paths use `<Svc>` (PascalCase service), `<svc>` (lower case), `<Aggregate>` / `<Aggregates>`.

---

## Recipe A. A new business feature (CRUD) in an existing service

Reference: Sales → Customers.

**Domain** ([02 §4](02-BACKEND.md#4-domain-layer))
1. `<Svc>.Domain/<Aggregates>/<Aggregate>.cs`: sealed aggregate, private constructor, `static Result<T> Create(...)`,
   intention methods returning `Result`, `IVersioned` if edited in a form, private EF constructor.
2. `<Aggregate>Id.cs` (`readonly record struct` over `Guid` with `New()`), `<Aggregate>Errors.cs` (codes, fields, max
   lengths), `I<Aggregate>Repository.cs`.
3. Domain tests for every rule and error.

**Application** ([02 §5](02-BACKEND.md#5-application-layer))
4. `Features/<Aggregates>/Commands/{Create,Update,Delete}<Aggregate>/` with command + handler.
5. `Features/<Aggregates>/Queries/{List<Aggregates>,Get<Aggregate>ById}/` + `I<Aggregate>ReadStore.cs`.
6. `<Aggregate>Dto.cs`, `<Aggregate>Mapping.cs` (`ToDto()`), `<Aggregate>Cache.cs` (tags) and `<Aggregate>Realtime.cs`
   (topic) if used.
7. Permission constants in `Permissions/<Svc>Permissions.cs` (`<Svc>.<Aggregates>.View` / `.Manage`).
8. Register the handlers in `DependencyInjection.cs`.
9. Application tests for each handler path.

**Infrastructure** ([03](03-DATA-AND-PERSISTENCE.md))
10. `Persistence/Configurations/<Aggregate>Configuration.cs` (UPPER_SNAKE names, keys, indexes, `ROW_VERSION`,
    `IsAuditable`).
11. `DbSet` in the `DbContext`; `Repositories/<Aggregate>Repository.cs`; `ReadModels/<Aggregate>ReadStore.cs`
    (`AsNoTracking`, projection, keyset paging if unbounded); `Caching/Cached<Aggregate>ReadStore.cs` if cached.
12. Register them in `DependencyInjection.cs`.
13. `dotnet ef migrations add Add<Aggregates> ...`; integration tests for the read store.

**Api** ([02 §7](02-BACKEND.md#7-api-layer))
14. `Requests/<Aggregate>Request.cs` with `[Description]`s and `Version` for updates.
15. `Endpoints/<Aggregates>/<Aggregate>Endpoints.cs`: group, names, descriptions, `Produces*`, `.WithIdempotency()` on
    create, `.RequirePermission(...)` last.
16. Manifest entries in `Permissions/<Svc>PermissionManifest.cs` (English + Arabic); `app.Map<Aggregate>Endpoints()` in
    `Program.cs` before `VerifyEveryEndpointRequiresAPermission()`.
17. Realtime topic declared in `Infrastructure/Realtime/<Svc>RealtimeTopics.cs` if screens should refresh themselves.

**Frontend** ([06](06-FRONTEND.md))
18. Run the service + Web.Bff; `npm run generate:api`.
19. `npm run generate:feature -- <module> <aggregates> page`.
20. `permissions.ts`, route `handle.permission`, `nav.ts`, query keys, realtime topic constant.
21. `api/use<Aggregates>Query.ts`, `api/use<Aggregate>Mutations.ts` (idempotency key on create, version on update).
22. `schema.ts` (same rules as the aggregate), `components/<Aggregate>FormDialog.tsx`, `components/<Aggregates>Table.tsx`,
    the page with loading/empty/error states, field error mapping, delete confirmation, History link to the audit trail.
23. Texts in `locales/ar/<module>.json` and `locales/en/<module>.json`.
24. `<aggregates>.test.tsx` covering [06 §13](06-FRONTEND.md#13-tests).

**Finish** ([11 §6](11-WORKFLOW-AND-DEFINITION-OF-DONE.md#6-definition-of-done))
25. All gates green; open the screen and use it against the real services; update the root README features table.

## Recipe B. A new business service

Reference: Inventory (simple) and Sales (with worker, gRPC, Integration).

1. **Decide** the bounded context: write `docs/CONTEXT-MAP.md` and `docs/UBIQUITOUS-LANGUAGE.md` for it; confirm no
   existing service owns the capability ([01 §2](01-ARCHITECTURE.md#2-kinds-of-projects)).
2. **Skeleton**: create `backend/Services/<Svc>/` exactly as [02 §1](02-BACKEND.md#1-service-skeleton) (copy the
   Inventory tree and rename; keep the `.gitkeep` folders), add the projects to `Company.sln` and a `<Svc>.slnf`.
3. **Project references** per layer (Domain → `BB.Domain`; Application → Domain, Contracts, `BB.Application`;
   Infrastructure → Application, `BB.Infrastructure`, `BB.Messaging`, `BB.Caching`, `Platform.Audit.Client`,
   `Platform.Notification.Client` (and `BB.Jobs` / `Platform.Integration.Client` when used); Api →
   Application, Infrastructure, `BB.Web`, `BB.Security`, `BB.Observability`, `Platform.Authorization.Client`,
   `Platform.Notification.Client`). Package versions only in `Directory.Packages.props`.
4. **Architecture tests**: `<Svc>.ArchitectureTests/LayerDependencyTests.cs` (copy Sales', change the names). Add the
   new service's prefix to the `OtherServices` list of the other services' tests.
5. **Database**: new Oracle user/schema `<SVC>`, connection string `<Svc>Db` (empty in `appsettings.json`, local value
   in `appsettings.Development.json`), `<Svc>DbContext` with the BB configurations it needs, first migration.
6. **Host**: `Program.cs` in the order of [02 §7](02-BACKEND.md#programcs-order); `AddPlatformObservability("<svc>")`;
   `<Svc>PermissionManifest`; `/health`, readiness, `--migrate`; `launchSettings.json` with the next free port.
7. **Kafka**: `Kafka:ClientId = <svc>-api`, `ConsumerGroupId = <svc>-service`; a `KafkaUser` with ACLs for the
   manifest topics it writes (`authz.permission-manifests.v1`, `notification.realtime-topics.v1`), the effective
   permissions it reads, `audit.entries.v1` and its own topics.
8. **Identity**: a machine client if it calls gRPC; `Authentication` section (audience `company-api`, `ServiceAudience`
   if it serves gRPC).
9. **Gateway**: route + cluster + openapi/swagger routes in `Web.Bff/appsettings.json`, the Swagger entry in
   `Web.Bff/Program.cs`, the destination override in `backend/BFF/deploy/helm/values.yaml`.
10. **Deploy**: `deploy/Dockerfile`, `deploy/helm/values.yaml`, CI `images` matrix, `.claude/launch.json`.
11. **Frontend**: add the service to `orval.config.ts`; `npm run generate:module -- <module>`.
12. **Docs**: root README (features, services, ports, topics, repository layout), `backend/README.md` section,
    `HOW-TO-RUN.md` settings, chart README table, [01-ARCHITECTURE.md §3](01-ARCHITECTURE.md#3-services-ports-and-ownership).
13. Build its first feature with Recipe A.

## Recipe C. Sharing data between two services

1. Prefer an event from the owner and a copy in the reader ([05 §1](05-MESSAGING-AND-INTEGRATION.md#1-choosing-the-transport)).
2. Owner: event records + topic + samples, `outbox.Enqueue` in every command that changes the data, a `republish`
   operator endpoint.
3. Reader: a local aggregate for the copy (`FromInventory(...)`, `ApplyChange(...)`, `MarkRemoved(...)`, ignores older
   events), its table and migration, consumer + Application handler, cache invalidation after save, realtime change.
4. Topics, `.dlq`, ACLs as code; contract samples; tests.
5. Only if the reader truly must wait for a fresh answer: gRPC (Recipe D).

## Recipe D. A synchronous gRPC call between services

1. Write down why the caller cannot continue without the answer and why a copy is not enough.
2. Server: `.proto` in `<Svc>.Contracts/Protos/<svc>/internal/v1/`, read methods `NO_SIDE_EFFECTS`; add the module to
   `backend/buf.yaml`; `AddPlatformGrpcServer()`, service class in `Api/GrpcServices/`,
   `MapPlatformGrpcService<T>().RequireServiceCaller("<svc>.internal")`; Helm `grpc.enabled: true`; `EXPOSE 8081`.
3. Identity: the scope and the caller's machine client (`Identity:ServiceScopes`, `Identity:MachineClients`).
4. Caller: `AddPlatformGrpcClient<T>("<svc>", audience: "<svc>", scope: "<svc>.internal")`, address and timeout in
   configuration, an anti-corruption adapter mapping failures to `Error.Unavailable(..., errorId)`.
5. Tests on both sides; the multipod spread check before production (`backend/README.md`).

## Recipe E. Calling a third party

1. Never from the business service. Define (or reuse) an Integration **capability** and operation in
   `Integration.Contracts`; implement it in a connector (`Integration.Connectors.<Vendor>`).
2. In the business service: a port in `Application/Abstractions` (`I<Thing>Verifier`), its adapter in
   `Infrastructure/AntiCorruptionLayer/Integration/`, a no-op default, an options switch (`Required | Off`).
3. Sync when the user must wait; async (`EnqueueAsync` + result handler) otherwise; inbound handler for partner events.
4. Allow the caller in `Integration:Callers`; follow [docs/INTEGRATION-PLAN.md](../INTEGRATION-PLAN.md).

## Recipe F. A new permission

[04 §3](04-SECURITY-AND-PERMISSIONS.md#3-permissions) and [04 §7](04-SECURITY-AND-PERMISSIONS.md#7-checklist-a-new-protected-endpoint).

## Recipe G. A new event

[05 §9](05-MESSAGING-AND-INTEGRATION.md#9-checklist-a-new-event).

## Recipe H. A new background job

[08 §6](08-BACKGROUND-JOBS.md#6-checklist-a-new-job). A service's first job also needs the worker host:
`<Svc>.Worker` (copy `Sales.Worker`: `<Svc>WorkerHost`, `Program.cs` with `--migrate`), `Add<Svc>Persistence` split
from the API-only registrations, `ApplyJobHistory()` and `JobLockConfiguration` in the `DbContext`, `Dockerfile.worker`,
`values.worker.yaml`, a `<svc>-worker` Kafka user, gateway routes `jobs-<svc>*`, the CI image, and the jobs screen
picks it up through the overview.

## Recipe I. A new screen on an existing API

[06 §14](06-FRONTEND.md#14-checklist-for-a-new-screen).

## Recipe J. A new setting

[09 §4](09-DEPLOYMENT-AND-CONFIG.md#4-configuration) rule 6.

## Recipe K. A new metric, alert or dashboard panel

[07 §5](07-OBSERVABILITY.md#5-metrics).
