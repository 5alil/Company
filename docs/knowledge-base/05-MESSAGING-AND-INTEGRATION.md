# 05. Messaging, service-to-service calls and third parties

How services exchange information: Kafka events (the default), gRPC (when the caller must wait), realtime pushes to
browsers, and third parties through Integration. Binding article: Constitution Article 3.
References: Inventory → Kafka → Sales (warehouses), Sales → Integration (tax numbers, CRM), Integration.Gateway → Sales
(partner queries).

---

## 1. Choosing the transport

```
Does the caller need the answer to finish its own request?
 ├─ No  → Kafka event or async request through the outbox            (the default)
 └─ Yes → Is the data owned by another of OUR services?
          ├─ Can I keep a Kafka-fed copy instead?  → yes: do that (Sales' WAREHOUSES)
          └─ No → gRPC through BB.Grpc, with a deadline and a service token
   Is it a third party?  → always Integration (Platform.Integration.Client), never a direct HTTP call
```

## 2. Kafka topics

- Name: `<owner-service>.<things>.v<n>`, lower case, plural, versioned: `inventory.warehouses.v1`,
  `identity.security-events.v1`, `integration.results.<caller>.v1`.
- Constants live in the producer's `<Svc>.Contracts/Topics.cs`. Consumers reference the constant, never a string copy.
- Partitions are fixed when the topic is created (12 for user/case/request keyed topics, 6 for entity keyed topics,
  3 for manifests, 1 for `.dlq`). Needing more partitions means a new versioned topic.
- Every topic read by an inbox consumer has a `<topic>.dlq` twin (1 partition, 14 days).
- Compacted topics only for "latest state per key" (manifests, effective permissions).
- Topics are created as code in **both** places, in the same commit:
  - `backend/deploy/kafka/kafka-topics.yaml` (Strimzi `KafkaTopic`, `replicas: 3`, `min.insync.replicas: 2`);
  - `backend/docker-compose.kafka.yml` (`kafka-init`, same partitions and config; the `.dlq` loop).
- Each deployable has its own `KafkaUser` in `backend/deploy/kafka/kafka-users.yaml` (SCRAM-SHA-512) with literal
  topic ACLs (`Write, Describe` for producers, `Read, Describe` for consumers) and a prefix group ACL `<client-id>-`.
  `Kafka:ClientId` = KafkaUser name = Helm `service` name (`sales-api`).
- Auto-creation is off everywhere. *Enforced by:* `KafkaDeployRulesTests`, `KafkaRulesTests`.

## 3. Events (the contract)

```csharp
namespace Inventory.Contracts.IntegrationEvents;

/// <summary>A warehouse was registered. Carries the full state, so a consumer needs no call back to Inventory.</summary>
public sealed record WarehouseCreated(Guid WarehouseId, string Code, string Name, string Location, DateTime OccurredAtUtc);
```

Rules:

1. A `sealed record` in `<Svc>.Contracts/IntegrationEvents/`, named in the past tense (`WarehouseCreated`,
   `UserDeactivated`, `SignInFailed`). The class name is the `event-type` header: never rename it.
2. Carry the **full state** a consumer needs (no "go and ask me" events) and `OccurredAtUtc`.
3. Primitives only (`Guid`, `string`, `DateTime` UTC, numbers, bool, enums as strings). No domain types.
4. The key decides the order: use the aggregate id (or the case/root id). Never change the key of an existing event.
5. Within `.v<n>`: add only **optional** fields (nullable or with a default) and new event types. Everything else is a
   new `.v<n+1>` topic. Never `[JsonRequired]`, never `UnmappedMemberHandling.Disallow`.
6. A baseline sample per event: `<Svc>.Contracts/Samples/<topic>/<EventType>.json`, written once; do not add new fields
   to it.
7. Contracts projects reference nothing of ours.

*Enforced by:* `EventContractTests`. Full rules and the checklist: [docs/EVENT-COMPATIBILITY.md](../EVENT-COMPATIBILITY.md).

## 4. Publishing (outbox)

```csharp
warehouses.Add(warehouse);
outbox.Enqueue(Topics.Warehouses, warehouse.Id.Value.ToString(), new WarehouseCreated(...));  // before the save
realtime.Changed(WarehouseRealtime.Topic, WarehouseRealtime.EntityType, id, RealtimeKind.Created);
await unitOfWork.SaveChangesAsync(cancellationToken);                                         // one transaction
await cache.InvalidateAsync(WarehouseCache.Tag);                                              // after the commit
```

- Inject `IOutbox` (`BB.Application.Messaging`) into the handler. A small extension method next to the feature
  (`outbox.EnqueueCreated(warehouse, now)`) keeps the mapping in one place.
- Never produce to Kafka directly from a use case.
- Registration: `services.AddKafkaMessaging(configuration)`, `services.AddKafkaOutbox<TDbContext>()`, the
  `OutboxMessageConfiguration` and `OutboxLockConfiguration` in the `DbContext`, the `OutboxSaveChangesInterceptor` on it.
- The publisher sends right after the commit, retries while Kafka is down, and only one pod publishes at a time
  (`OUTBOX_LOCK`). The trace context travels in the headers.
- When a consumer may have missed history (a new consumer, data created before the topic), give the producer an
  operator endpoint that re-sends full state (`POST /warehouses/republish`).

## 5. Consuming (inbox)

Two classes, two layers:

```csharp
// Infrastructure/Messaging/Consumers: transport only
internal sealed class InventoryWarehouseEventsConsumer(IServiceScopeFactory scopes, IOptions<KafkaOptions> options,
    TimeProvider time, ILogger<InventoryWarehouseEventsConsumer> logger)
    : KafkaInboxConsumer<SalesDbContext>(scopes, options, time, logger)
{
    protected override string Topic => Topics.Warehouses;

    protected override async Task<bool> HandleAsync(string eventType, string payload, IServiceProvider services, CancellationToken ct)
    {
        var handler = services.GetRequiredService<WarehouseEventsHandler>();
        switch (eventType)
        {
            case nameof(WarehouseCreated): await handler.Handle(Read<WarehouseCreated>(payload), ct); return true;
            // ...
            default: return false;   // unknown event types are logged and skipped
        }
    }
}

// Application/IntegrationEventHandlers/<Producer>: the business reaction, NO SaveChanges
public sealed class WarehouseEventsHandler(IWarehouseRepository warehouses, IClock clock, ICacheInvalidator cache, IRealtimeNotifier realtime)
{
    public async Task Handle(WarehouseCreated e, CancellationToken ct) { /* upsert the copy */ }
    public Task AfterSaveAsync() => cache.InvalidateAsync(WarehouseCache.Tag);   // after the inbox save committed
}
```

Rules:

1. Derive from `KafkaInboxConsumer<TDbContext>`; register with `services.AddKafkaConsumer<T>()`; set
   `Kafka:ConsumerGroupId` (`<svc>-service`); apply `InboxMessageConfiguration` in the `DbContext`.
2. The base class gives: exactly-once processing by message id (`INBOX_MESSAGES` in the same transaction), retries, then
   a copy to `<topic>.dlq` so the partition is not blocked, trace context continued, consumer-lag metrics.
3. Handlers are **idempotent** and tolerate out-of-order or old events: apply full state and ignore events older than the
   copy (`LAST_EVENT_AT_UTC`).
4. Deserialize with `MessageHeaders.JsonOptions`.
5. Keep deleted upstream records as inactive copies when local data still points to them (Sales marks a warehouse
   "deleted in Inventory").
6. In a business service, Kafka consumers run in the **API host only**, never in its `<Svc>.Worker`
   ([BACKGROUND-JOBS-PLAN.md](../BACKGROUND-JOBS-PLAN.md) D12). A platform worker whose purpose is consuming (for example
   `Integration.Worker` for `integration.requests.v1`) is designed that way in its plan.
7. Every event a consumer reads must have a baseline sample (contract test).

## 6. Realtime pushes to the browser

- A service declares its topics `<svc>.<things>` with the permission needed to subscribe (the same permission as the
  read they refresh) in `Infrastructure/Realtime/<Svc>RealtimeTopics.cs`, and registers
  `AddPlatformRealtime(configuration, <Svc>RealtimeTopics.Service, <Svc>RealtimeTopics.Declare)`. Only the API host
  publishes the topic manifest; a worker uses `AddPlatformRealtimeNotifier(...)`.
- Topic constants live next to the feature (`<Aggregate>Realtime.Topic`, `.EntityType`).
- Call `IRealtimeNotifier.Changed(topic, entityType, entityId, RealtimeKind.X)` **before** the save, in the same unit of
  work. The message is thin: never business fields.
- Only `Notification` references SignalR (`RealtimeRulesTests`). The frontend side is in
  [06-FRONTEND.md §6](06-FRONTEND.md#6-realtime).

## 7. gRPC between our services

Serving (reference: `Sales.Contracts/Protos/sales/internal/v1/sales_internal.proto`, `Sales.Api/GrpcServices`):

```csharp
builder.AddPlatformGrpcServer();                                   // Grpc:Port, HTTP/2 only (8081 in containers)
app.MapPlatformGrpcService<SalesInternalGrpcService>().RequireServiceCaller("sales.internal");
```

- `.proto` files in `<Svc>.Contracts/Protos/<svc>/internal/v<n>/`, package `<svc>.internal.v<n>`, generated with
  `GrpcServices="Both"`. Linted and checked for breaking changes by Buf (`backend/buf.yaml`, CI job `protos`): add the
  module to `buf.yaml`.
- Mark read methods `option idempotency_level = NO_SIDE_EFFECTS;` (and safe writes `IDEMPOTENT`), so the client may
  retry them on another pod.
- Validation through `IGrpcRequestValidator<T>` → `INVALID_ARGUMENT` with field errors. Unexpected exceptions →
  `INTERNAL` with an `error-id` trailer (automatic).
- Answer only what the caller needs (a partner query gets a status, not the customer).
- Helm: `grpc.enabled: true` (headless `<release>-grpc` Service, NetworkPolicy, preStop drain).

Calling:

```csharp
builder.Services.AddPlatformGrpcClient<SalesInternal.SalesInternalClient>("sales", audience: "sales", scope: "sales.internal");
```

- `Grpc:Clients:<target>:Address` = `dns:///<release>-grpc.<namespace>.svc.cluster.local:8081` in Kubernetes,
  `dns:///<svc>:8081` in compose, `http://localhost:<port>` in Development only.
- Deadline on every call (`Grpc:Clients:<target>:Timeout`, default 5 s); inside a gRPC call the incoming deadline
  applies. Round-robin per call over every pod, retries only `UNAVAILABLE` on idempotent methods, a circuit breaker per
  target.
- The caller wraps the client in an anti-corruption adapter in its Infrastructure and maps failures to
  `Error.Unavailable(..., errorId)`.
- Only `BB.Grpc` creates channels or clients; no Web.Bff route or ingress reaches a gRPC port (`GrpcRulesTests`).

## 8. Third parties: the Integration service

- A business service never calls an external system. It asks Integration for a **capability**
  (`party-verification`, `crm`) through `Platform.Integration.Client`:
  - **sync** (the user waits): `IIntegrationClient.<Capability>.<Operation>Async(...)` → `IntegrationResult<T>`
    (outcome, value, rejection, call id, error id; `ToProblem()` for HTTP);
  - **async** (can finish later): `IIntegrationClient.EnqueueAsync(operationId, request, new EnqueueOptions {
    CorrelationId, OrderingKey })` in the same transaction as the change; results come back on
    `integration.results.<svc>.v1`, handled with `AddIntegrationResults<TDbContext>()` +
    `AddIntegrationResultHandler<THandler>(operationId)`;
  - **inbound** (a partner tells us something): `AddIntegrationInboundHandler<TEvent, THandler, TDbContext>(capability)`.
- The service hides Integration behind its own port (`ITaxNumberVerifier`, `ICrmCustomerSync`) implemented in
  `Infrastructure/AntiCorruptionLayer/Integration/`, with a no-op default when the feature is switched off by
  configuration.
- Which caller may use which capability is configuration (`Integration:Callers`), the vendor's details live in a
  **connector** (`Integration.Connectors.<Vendor>`), which references only the connector SDK and
  `Integration.Contracts` (`IntegrationRulesTests`).
- Partners reach us only through `Integration.Gateway` (signed webhooks and queries); never route a partner to a business
  service.
- Details: [docs/INTEGRATION-PLAN.md](../INTEGRATION-PLAN.md), `backend/README.md` "Platform service: Integration".

## 9. Checklist: a new event

1. Record in `<Svc>.Contracts/IntegrationEvents/`, topic constant in `Topics.cs`, sample JSON in `Samples/<topic>/`.
2. `outbox.Enqueue(...)` in the handler before the save; registration of outbox + interceptor if new to the service.
3. Topic (+ `.dlq` if an inbox reads it) in `kafka-topics.yaml` and `docker-compose.kafka.yml`; ACLs in
   `kafka-users.yaml` for the producer and every consumer.
4. Consumer + Application handler + `AddKafkaConsumer<T>()` + `Kafka:ConsumerGroupId` in the consuming service.
5. Tests: handler test (idempotent, old event ignored); `dotnet test` runs the contract and deploy-rule tests.
6. Table row in the root README "Messaging between services".
