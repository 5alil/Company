# Architecture assessment of the Company platform, round 2

**Review date** 9 December 2026 · **Revision** `assessment/round2 @ 861060b` (same commit as `main`) · **Previous round** [Astra High Review Round 1](../Astra%20High%20Review%20Round%201/PLATFORM-READINESS-REVIEW.en.md) at `d9f2518`

**Target under review.** An enterprise platform of microservices on Kubernetes with several pods per service, Redis caching, SignalR with a Redis backplane, and event-driven integration over Kafka, serving **5,000 users working at the same time**.

---

## 1. Verdict: can we rely on it?

**The architecture is reliable, but the implementation is not production-ready for 5,000 concurrent users yet.**

| Question | Answer |
|---|---|
| Is the architecture the right one for the target? | **Yes.** The boundaries, patterns and technology choices match what a 5,000-user, multi-pod, event-driven platform needs. |
| Is the engineering quality good enough to build on? | **Yes.** The code is consistent, layered, documented, and has more than 600 automated tests, including architecture rules. The team documents its own known gaps honestly ([HOW-TO-RUN §4.4](../../HOW-TO-RUN.md)). |
| Can it go to production with several pods per service today? | **No.** There is no Kubernetes deployment at all. The business services are unsafe with more than one pod (the outbox and background jobs). Kafka has no authentication, and the permission feed travels over it. |
| Can it serve 5,000 concurrent users today? | **Unknown, and not provable from this repository.** No load test, metrics, SLO or capacity baseline exists. The design has no obvious ceiling below 5,000 users. Several settings, however, would fail first: Oracle pools, per-IP sign-in limits, and refetch storms. |

**Recommendation.** Adopt this platform as the foundation and keep building on it. Do **not** promise a go-live date for 5,000 users until the eight P0 items in §5 are closed and a load test (§7) shows the numbers. Most of the P0 work is well understood and bounded. The design does not need to be redone.

### Readiness by capability

Scale: **Ready** · **Partial** (works, with known gaps) · **Not ready**

| Required capability | Status | One-line reason |
|---|---|---|
| Microservice boundaries and data ownership | **Ready** | One Oracle schema per service, Clean Architecture per service, and architecture tests that enforce the layering |
| Event-driven integration (Kafka) | **Partial** | Outbox, inbox, idempotent producer and trace propagation are in place. The outbox is unsafe with several pods, there is no dead-letter topic, and there is no TLS/SASL |
| Caching (Redis) | **Ready** | FusionCache with an L1 in memory, an L2 in Redis and a backplane, fail-safe, and tag invalidation. It covers only three read paths so far |
| SignalR with a Redis backplane | **Ready** (design) / **Partial** (scale) | WebSockets only, with no sticky sessions, one dispatch per change, and a resync after a backplane loss. Refetch storms remain at scale |
| Multi-pod state (sessions, keys, rate limits) | **Partial** | The BFF and Notification are verified with several pods. Inventory, Sales, AuthZ, Audit and Identity are not safe or not verified |
| Kubernetes deployment | **Not ready** | Dockerfiles only. Every Helm folder is empty (`.gitkeep`). There are no probes, resources, HPA, PDB, ingress or CI/CD |
| Security | **Partial** | The BFF session design is strong. Kafka is unauthenticated, the access token is in localStorage, there are no security headers, OpenAPI is public, and there is no mTLS |
| Data layer (Oracle) | **Partial** | No pool sizes, no command timeouts, no optimistic concurrency, `LIKE '%x%'` searches, and the OpenIddict token tables grow without limit |
| Observability | **Partial** | ECS logs, error ids and a trace id across Kafka. There are no metrics, dashboards, alerts or SLOs |
| Proven capacity for 5,000 users | **Not ready** | Never measured |

---

## 2. Scope and method

- Read the full backend (BFF, 7 building blocks, Identity, Authorization, Audit, Notification, Inventory, Sales, Payments), the frontend shell and its realtime and auth code, and the Compose, nginx and Docker files.
- Checked every round-1 finding against the code at `861060b` (§4).
- Ran the backend test suite (§8). I did not run Oracle or Kafka, the multi-pod Compose stack, or any load test.
- Two parallel reviewers covered the data path and the security/frontend path. I verified their main claims against the code before including them.

---

## 3. Strong points

1. **Correct service boundaries and data ownership.** Each service owns its Oracle schema. Sales keeps a local warehouse projection, so it keeps working when Inventory is down. JWTs and permissions are checked locally, with no synchronous call to a central service on each request. [Sales read model](../../backend/Services/Sales/src/Sales.Infrastructure/Persistence/ReadModels/WarehouseReadStore.cs)
2. **Transactional messaging.** The outbox row is written in the same transaction as the change. The inbox stores the message id with the handler's changes before the offset is stored. The producer uses `acks=all` and idempotence. This is the textbook way to keep services consistent without distributed transactions. [Outbox publisher](../../backend/BuildingBlocks/BB.Messaging/Outbox/OutboxPublisher.cs) · [Inbox consumer](../../backend/BuildingBlocks/BB.Messaging/Inbox/KafkaInboxConsumer.cs) · [Producer](../../backend/BuildingBlocks/BB.Messaging/KafkaProducer.cs)
3. **A caching layer of professional quality.** FusionCache with:
   - L1 in pod memory, L2 in Redis, and a Redis backplane so a write on one pod evicts the memory copies on the others;
   - fail-safe, so the last value is served when both Redis and the database fail;
   - soft and hard factory timeouts, jitter, and a circuit breaker;
   - environment and service key prefixes;
   - a deliberate fix for losing an invalidation made while Redis was down;
   - invalidation that never throws after the commit. [BB.Caching](../../backend/BuildingBlocks/BB.Caching/DependencyInjection.cs) · [Invalidator](../../backend/BuildingBlocks/BB.Caching/HybridCacheInvalidator.cs)
4. **A realtime design that scales out without sticky sessions.**
   - SignalR uses WebSockets only with `skipNegotiation`, so no request depends on the same pod.
   - All Notification pods share one consumer group, so each change is dispatched once and reaches every pod through the Redis backplane.
   - A pod that loses the backplane tells only its own clients to resync.
   - Clients reconnect with jittered exponential backoff.
   - Subscriptions to a topic are checked against permissions, and the connection closes when the token expires.
   - [Hub setup](../../backend/Platform/Notification/src/Notification.Api/NotificationServiceExtensions.cs) · [Dispatcher](../../backend/Platform/Notification/src/Notification.Api/Messaging/RealtimeDispatcher.cs) · [Changes consumer](../../backend/Platform/Notification/src/Notification.Api/Messaging/Consumers/RealtimeChangesConsumer.cs)
5. **Session state on the BFF is now shared across pods (fixed since round 1).**
   - The Data Protection key ring lives in Redis and is encrypted at rest with a certificate.
   - Refresh-token rotation is coordinated across pods with Redis Lua scripts (claim, shared result, revocation).
   - Rate-limit counters live in Redis, with a per-pod fallback.
   - All of this is covered by two-host integration tests. [Refresh coordinator](../../backend/BFF/Web.Bff/Auth/RefreshCoordinator.cs) · [Data Protection](../../backend/BuildingBlocks/BB.Redis/DataProtection/PlatformDataProtection.cs) · [Redis rate limiter](../../backend/BFF/Web.Bff/RateLimiting/RedisFixedWindowRateLimiter.cs)
6. **Redis is split into roles.** *Cache* and *Coordination* are separate connections with separate eviction rules, so cache pressure cannot evict session keys once they run on separate instances. The keyspace has an environment prefix. [BB.Redis](../../backend/BuildingBlocks/BB.Redis/RedisConnections.cs)
7. **Traceability.** The `traceparent` header goes from the browser through YARP and the services and into Kafka headers. Logs are ECS JSON with error ids. Access tokens never reach the logs: the hub token is stripped from both the nginx and the application logs. [Request logging](../../backend/BuildingBlocks/BB.Observability/RequestLogging/RequestLoggingMiddleware.cs) · [nginx](../../backend/multipod/nginx.conf)
8. **Engineering discipline.**
   - Architecture tests guard the layering, caching and realtime rules.
   - There is a generated API client (orval) for the frontend.
   - Every phase has a written plan and a runbook.
   - The team keeps its own list of what blocks go-live ([HOW-TO-RUN §4.4](../../HOW-TO-RUN.md), [PLATFORM-CHALLENGES](../PLATFORM-CHALLENGES.md)). This lowers delivery risk considerably.

---

## 4. What changed since round 1

| Round-1 item | Status at `861060b` |
|---|---|
| 1 · P0 Outbox publishing across replicas | **Open, unchanged.** Every host still registers the publisher, with no row claim. The class itself says "One instance per service is assumed" ([OutboxPublisher.cs:24](../../backend/BuildingBlocks/BB.Messaging/Outbox/OutboxPublisher.cs), [DependencyInjection.cs:39](../../backend/BuildingBlocks/BB.Messaging/DependencyInjection.cs)). The multi-pod Compose file still runs **3 Inventory replicas** ([docker-compose.multipod.yml:102-103](../../backend/docker-compose.multipod.yml)), which contradicts the run guide's "run 1 pod each". |
| 2 · P0 Session continuity across BFF instances | **Fixed** (phases C1 and C5): shared encrypted key ring, distributed refresh coordination, distributed rate limits, and two-host tests. |
| 3 · P0 Readiness and permission freshness | **Open, unchanged.** No file in `Platform.Authorization.Client` has changed. Readiness latches true for good, there is no lag or freshness signal, and readiness still does not check Oracle. |
| 4 · P0 Repeatable deployment and failover | **Open.** Dockerfiles for the BFF and Notification were added. Helm is still empty, and there is no CI/CD, no ingress manifest, and a single Kafka broker with replication factor 1. |
| 5 · P1 Latency, availability, SLOs | **Open.** There are no metrics, dashboards, alerts or baseline. |
| 6 · P1 Load control at the gateway and Oracle | **Partly addressed.** Warehouse lists and audit facets are now cached. There are no per-route timeouts or concurrency limits, offset paging is unchanged, and so is the unbounded republish. |
| 7 · P1 Malformed events, rebuilds, write consistency | **Open.** There is no dead-letter topic, and a failing message is retried forever and blocks its partition. There is no optimistic concurrency and no idempotency keys. |
| 8 · P0 Data recovery and secrets | **Partly addressed.** A Redis password is enforced and the key ring is encrypted. Kafka still has no TLS/SASL, and no recovery drill exists. |
| 9 · P1 Integration tests | **Partly addressed.** Sales and Inventory now have cache tests, but the `UnitTest1.cs` placeholders remain and there is still no Oracle or Kafka end-to-end test. |

**Summary:** the caching and realtime work (phases C0–C6) was done well and closed round-1 item 2. Items 1, 3, 4 and 7, the core multi-pod and production items, have not moved.

---

## 5. Weak points and risks, by priority

**P0** = must be fixed before several pods of a business service, or before production. **P1** = must be fixed before 5,000 users. **P2** = should be fixed.

### P0-1 · The outbox publisher races when a service has more than one pod
Every pod reads the same oldest 50 pending rows and sends them, one awaited `ProduceAsync` at a time. Status is saved only at the end of the batch. With N pods:
- each event is sent up to N times;
- the throughput of a single publisher is bounded by the broker's round trip per message;
- one failing row stops the batch for every key (head-of-line blocking).

The inbox drops the duplicates, so data stays correct, but ordering and capacity suffer. [OutboxPublisher.cs:88-113](../../backend/BuildingBlocks/BB.Messaging/Outbox/OutboxPublisher.cs)
**Fix:** row claims with `FOR UPDATE SKIP LOCKED` and a lease, keeping per-key order (claim by key), or a single elected publisher per service (a Kubernetes Lease or a Redis lock). Produce in batches and mark rows as each delivery is acknowledged.

### P0-2 · There is no Kubernetes deployment at all
- The seven `deploy/helm/` folders contain only `.gitkeep`.
- There is no frontend image and no CI/CD pipeline.
- The Dockerfiles run as **root**, because `USER $APP_UID` is missing.
- Migrations run automatically only in Development. The seeders run check-then-create on every start of every pod.

The probes, `preStop`, rollout, resources and autoscaling rules are written only as prose ([HOW-TO-RUN §4.2](../../HOW-TO-RUN.md)).
**Fix:** one Helm chart (or Kustomize base) per service, with probes, resources, a PDB, anti-affinity, an HPA, and a migration/seeder Job per release. A pipeline that builds, scans, deploys and runs a smoke test. Also a frontend image or CDN path, and an ingress definition that keeps query strings out of the logs.

### P0-3 · Kafka is unauthenticated and carries the permissions
`KafkaOptions` has no TLS or SASL settings, and the brokers use PLAINTEXT. Anyone who can reach the brokers can publish to `authz.effective-permissions.v1` and **grant themselves any permission**: every pod trusts that topic for authorization. [KafkaOptions.cs](../../backend/BuildingBlocks/BB.Messaging/KafkaOptions.cs) · [docker-compose.kafka.yml](../../backend/docker-compose.kafka.yml)
**Fix:**
- TLS with SASL (SCRAM or mTLS) settings in `KafkaOptions` for producers, consumers and admin clients;
- topic-level ACLs, where only AuthZ may write to permission topics;
- in production, 3 brokers with replication factor 3 and `min.insync.replicas=2`.

### P0-4 · Permission revocation is neither bounded nor detected
Every pod (the BFF and Notification included) holds every user's permissions in memory, from a compacted topic. Readiness turns true once and never goes back. If a pod's consumer stalls, it keeps **granting revoked permissions with no alarm**. This is unchanged since round 1. [SnapshotConsumer.cs](../../backend/Platform/Authorization/src/Platform.Authorization.Client/Cache/SnapshotConsumer.cs) · [PermissionCache.cs](../../backend/Platform/Authorization/src/Platform.Authorization.Client/Cache/PermissionCache.cs)
**Fix:** agree a maximum revocation delay, such as 60 s. AuthZ publishes a heartbeat on a regular interval. A pod whose last heartbeat is older than the limit turns unready and denies sensitive operations. Export consumer lag as a metric.

### P0-5 · Sign-in and refresh rate limits are per client IP
Sign-in is limited to **10 per minute** and refresh to **30 per minute**, both **per IP** and shared across pods. An enterprise behind one NAT, proxy or VDI egress address shares a single bucket:
- a morning peak of 5,000 sign-ins over 30 minutes is about 167 per minute, so **about 94 % of attempts are rejected**;
- access tokens last 15 minutes, so 5,000 users need about 333 refreshes per minute against a limit of 30.

A 429 on refresh is not retried, and the user sees errors. [AuthRateLimiting.cs:42-70](../../backend/BFF/Web.Bff/RateLimiting/AuthRateLimiting.cs)
Also, `ForwardedHeaders:KnownNetworks` is empty by default. If it is not set, every user appears as the ingress IP.
**Fix:**
- confirm the network layout with the infrastructure team;
- for sign-in, limit per account plus a much larger per-IP ceiling;
- for refresh, limit per session or per user instead of per IP;
- fail startup if no trusted proxy is configured outside Development.

### P0-6 · Oracle capacity and data safety are not configured
- There is no `Max Pool Size`, no command timeout and no retry policy in any service, so the driver's defaults apply: 100 connections per pod, and as far as I know no command timeout.
- Five services across, say, 3 pods each could open up to **1,500 sessions**, all on one Oracle instance (FREEPDB1).
- When Oracle slows down, every pool grows and the instance runs out of sessions.
- There is **no optimistic concurrency** on Customer, Warehouse, Role or User, so the last write silently wins. The only exception is `UserAccess.PermissionsVersion`. A concurrency or unique-key exception returns **500**.
- Customer e-mail uniqueness is check-then-insert with no unique index.

[Inventory DbContext registration](../../backend/Services/Inventory/src/Inventory.Infrastructure/DependencyInjection.cs) · [PlatformExceptionHandler.cs:40](../../backend/BuildingBlocks/BB.Observability/Errors/PlatformExceptionHandler.cs)
**Fix:**
- an explicit pool size and command timeout per service, chosen against a DBA-agreed session budget;
- a row-version column on every editable aggregate, with the conflict mapped to 409;
- unique indexes for business keys;
- Oracle readiness in `/health/ready`.

### P0-7 · Background jobs run in every pod
The audit retention job deletes the same batches on every pod. The AuthZ snapshot reconciler republishes on every pod start. The Identity and AuthZ seeders race at startup. Identity, AuthZ and Audit have **never run as more than one pod**: Compose runs one of each. [AuditRetentionJob.cs](../../backend/Platform/Audit/src/Audit.Infrastructure/BackgroundJobs/AuditRetentionJob.cs)
**Fix:** a leader lease for singleton jobs, or a separate worker deployment with `replicas: 1`. Seeders belong in the release Job. Verify Identity, AuthZ and Audit with two pods each.

### P0-8 · The browser and the edge are not hardened
- **The access token is stored in `localStorage`.** It is encrypted with a non-exportable key, but any script injected into the page can still use it. [tokenStorage.ts](../../frontend/src/shared/auth/tokenStorage.ts)
- No security headers are set anywhere: no CSP, HSTS, frame-ancestors or nosniff.
- **OpenAPI documents are anonymous in every environment**, including the Identity and AuthZ admin surfaces. [ApiDocumentationExtensions.cs:54](../../backend/BuildingBlocks/BB.Web/ApiDocumentationExtensions.cs)
- `AllowedHosts: "*"`.
- Traffic from the BFF to the services is plain HTTP with no mTLS.

**Fix:**
- keep the access token in memory only, or move to a cookie-only BFF;
- add a strict CSP and the other security headers at the ingress;
- expose OpenAPI only outside production, or behind auth;
- use a service mesh, or network policies at minimum.

### P1-1 · Refetch storms from realtime
Each `changed` message invalidates the queries at once, with no spread. Each reconnect calls `invalidateQueries()` on **everything**, and so does each resync:
- every client reconnects at least every 15 minutes when its token expires, so 5,000 users cause about 5–6 full refetches per second;
- a Redis blip on one Notification pod makes **all its clients refetch every query at the same instant**;
- a change on a widely shared topic makes every subscriber refetch the same list within milliseconds.

Only three reads are cached today: the Inventory and Sales warehouse lists and the audit facets. Customer lists, for example, go straight to Oracle. [RealtimeProvider.tsx:24](../../frontend/src/app/providers/RealtimeProvider.tsx) · [useRealtimeTopic.ts:30](../../frontend/src/shared/realtime/useRealtimeTopic.ts) · [realtimeClient.ts:179](../../frontend/src/shared/realtime/realtimeClient.ts)
**Fix:**
- add random jitter (0–2 s) before a refetch triggered by realtime, and limit resync to the active screen;
- renew the access token on the existing connection before it expires instead of letting the hub close it;
- cache the hot lists with tag invalidation;
- consider sending small deltas in the message for high-fan-out topics.

### P1-2 · Poison messages block a partition forever
A message that keeps failing is retried every 5 seconds without end, and nothing behind it on that partition is processed. There is no dead-letter topic or quarantine. If `AfterSaveAsync` (the cache invalidation) throws, the message is retried and then skipped as a duplicate, so the invalidation is lost until the cache entry expires (up to 10 minutes). [KafkaInboxConsumer.cs:112-125](../../backend/BuildingBlocks/BB.Messaging/Inbox/KafkaInboxConsumer.cs)
**Fix:** bounded retries, then a dead-letter topic with the reason, plus a replay tool and an alert on dead-letter growth.

### P1-3 · No capacity evidence or operating signals
There are no metrics (no OpenTelemetry or Prometheus), no dashboards, no alerts, no SLOs, and no load-test scripts. The team cannot say today how many users one pod serves, or what breaks first. **Fix:** see §7.

### P1-4 · Queries that degrade as data grows
- Offset paging plus `COUNT` on every list.
- `UPPER(col) LIKE '%term%'` searches that no index can help, on Customers, Warehouses, Users and Audit.
- No index on the Customer columns used for e-mail and name searches.

[CustomerReadStore.cs](../../backend/Services/Sales/src/Sales.Infrastructure/Persistence/ReadModels/CustomerReadStore.cs)
**Fix:** keyset paging where the screen allows it, Oracle Text or prefix search, and indexes checked with execution plans on realistic volumes.

### P1-5 · Identity token tables grow without limit
OpenIddict writes token rows, and nothing prunes them: there is no `Prune` call and no Quartz job. Refresh rotation alone adds about **160,000 rows per working day** for 5,000 users. [OpenIdConnectServerExtensions.cs](../../backend/Platform/Identity/src/Identity.Api/OpenIdConnect/OpenIdConnectServerExtensions.cs)
**Fix:** a scheduled pruning job, run as a singleton.

### P1-6 · Redis is a hard dependency for sessions
If the Coordination Redis is unavailable, refresh returns 503, and within 15 minutes every user is blocked. If Redis loses its data (a flush, or failover without persistence), **every user is signed out**, because the key ring is gone. There is no production Redis definition, and the Compose setup shares one instance for both roles with no `maxmemory`. The refresh coordinator's scripts are not safe under Redis Cluster.
**Fix:** a Coordination Redis with high availability (Sentinel, 1 primary, 2 replicas) and AOF persistence, kept separate from the Cache instance. Back up the key ring. Alert on Redis availability.

### P2 · Should be fixed
- Payments is an empty scaffold.
- The Files, MasterData, Scheduler and Workflow services are only README files.
- `BB.Infrastructure` is empty.
- Kafka topics have 3 partitions, so at most 3 consumers per group do useful work. Plan partitions before scaling consumers.
- No previous signing key can be published, so rotating Identity keys invalidates tokens already issued.
- There is no fallback when a corporate proxy blocks WebSockets. Long polling is disabled deliberately, so confirm with the network team.
- `global.json` pins SDK 10.0.404 exactly (with roll-forward). A build machine on 10.0.401 cannot build without changes.

---

## 6. Capacity view for 5,000 concurrent users

These are estimates from the code and common assumptions, **not measurements**. They show where to look first.

| Resource | Estimate at 5,000 users | Assessment |
|---|---|---|
| HTTP load at the BFF | About 250–500 requests per second on average (one request every 10–20 s per active user), and 3× that at peak | Well within .NET and YARP capacity on 3 BFF pods. The bottleneck is downstream |
| SignalR connections | About 5,000–7,500 WebSockets (users × tabs) | Easy for 3 Notification pods. Autoscale on connections per pod, not CPU |
| Reconnects (token expiry) | About 5–6 per second continuously, each followed by a **full refetch** | **Risk** (P1-1) |
| Refresh calls | About 333 per minute | **Fails** if users share an egress IP (P0-5) |
| Oracle sessions | Up to 100 per pod × services × pods; 1,500 at 3 pods each | **Risk** without a budget (P0-6) |
| Kafka | Low event volume for business changes. 3 partitions limit consumers to 3 per group | Adequate, but it needs TLS and replication (P0-3) |
| Redis | Cache entries plus refresh-coordination keys (an estimated several hundred thousand keys per 8 hours) plus backplane traffic | Adequate if sized and run with high availability (P1-6) |
| Permission cache per pod | All users' permissions on every pod | Fine in memory at 5,000 users. The issue is staleness, not size (P0-4) |
| Identity token rows | About 160k or more per working day, never pruned | **Grows without limit** (P1-5) |

**Conclusion:** nothing in the design caps the platform below 5,000 users. What would break first is configuration and operating behaviour: Oracle pool exhaustion, per-IP throttling, refetch storms, and unbounded tables. All of these can be fixed.

---

## 7. Go-live gate: what "we can rely on it" must mean

Treat the platform as reliable for 5,000 users only when all of the following are demonstrated on a staging cluster that represents production.

1. **Deployment:** a clean install with Helm through CI, a rolling update and a rollback with no lost sessions, and migrations run by a Job.
2. **Several pods:** 2 or more replicas of **every** service. A change in Inventory appears in Sales, Audit and a second browser exactly once while a pod of each is killed.
3. **Load test** (k6 or NBomber), scripted from real user journeys:
   - ramp to 5,000 virtual users, then a 2× spike, then a 2-hour soak;
   - report p95 and p99 latency per route, the error rate, Oracle sessions, consumer lag, the age of the oldest outbox row, and the number of hub connections per pod;
   - run it once with one pod of each service killed.
4. **Failure drills:**
   - Kafka broker down: the outbox drains afterwards and no events are lost.
   - Redis primary failover: sessions survive and clients resync without a storm.
   - Oracle slow: pools stay bounded and requests time out cleanly.
   - Permission feed stalled: the pod turns unready within the agreed limit.
5. **Security:** Kafka TLS, SASL and ACLs; secrets from a vault; CSP and HSTS; OpenAPI not public; a penetration test of the BFF and the hub.
6. **Operations:** dashboards and alerts for the signals above, a runbook per service, and an RTO/RPO recovery rehearsal covering Oracle, Kafka offsets and the Redis key ring together.

### Suggested sequence

| Step | Content | Exit evidence |
|---|---|---|
| 1. Multi-pod correctness | P0-1, P0-4, P0-6 (pools, concurrency), P0-7 | Two-pod tests for every service pass, including outbox and revocation tests |
| 2. Deployable | P0-2, P0-3, P0-8, P1-6 | Install, upgrade and rollback through CI on staging |
| 3. Measurable | P1-3 metrics, dashboards and SLOs, P0-5 rate-limit redesign | Baseline numbers at 1,000 users |
| 4. Proven at 5,000 | P1-1, P1-2, P1-4, P1-5, then the load and failure drills | The go-live gate above is green |

---

## 8. Building on it: what is cheap and what is costly to change later

**Scope confirmed with the product owner on 9 December 2026:** the platform serves **one organisation**. Multi-tenancy and multi-region are not planned. That removes the only scenario that would mean redesigning the platform: the code has no tenant concept at all.

**Cheap to fix later.** None of these changes an API contract. Where each fix lives, verified line by line in the [findings register](FINDINGS-REGISTER.ar.md):

| Fix | Where it lives |
|---|---|
| Dead-letter topic, metrics | Shared libraries only (`BB.Messaging`, `BB.Observability`) |
| Rate-limit partitioning | `Web.Bff` only |
| Helm, CI/CD, non-root images | New files, plus one line per Dockerfile |
| Outbox | `BB.Messaging` only with a single elected publisher. A row lease needs new columns, so a migration in each of the 4 schemas that hold `OUTBOX_MESSAGES` |
| Kafka TLS, SASL and ACLs | 7 client configurations in 3 projects: `BB.Messaging`, `Platform.Authorization.Client` and `Notification.Api`. No business service changes |
| Oracle pools and timeouts | Pool size is configuration only. The command timeout is one line in each of the 5 `DependencyInjection` files |
| Readiness | An Oracle check is one line per service. Detecting stale permissions also needs a heartbeat published by AuthZ |
| Background jobs and seeders | The code of the Audit, AuthZ and Identity services, not the shared libraries |

**The access token in `localStorage`.** Only [tokenStorage.ts](../../frontend/src/shared/auth/tokenStorage.ts) touches it, enforced by ESLint, so keeping the token in memory only is a one-file change. Moving to a cookie-only BFF costs more: the SignalR hub takes the same token, and `/hubs` goes straight to Notification without passing through the BFF.

**Costly to change later.** Each new screen or service adds to the cost, so decide these before adding business modules:

| Decision | Today | Why decide now |
|---|---|---|
| Optimistic concurrency on edits | No version or `ETag` on any editable resource | Adding it later changes every update API and every edit form |
| List paging | Offset (`Page`, `TotalCount`); only Audit uses a cursor. `PagedResult` is defined separately in 4 services | Switching a list to a cursor later changes its contract and its UI (no "jump to page N") |
| Idempotency of commands | None | It is part of the HTTP contract that clients must send |
| Kafka partition counts | 3 per topic | Increasing them later moves keys to other partitions and breaks per-key ordering for event topics during the move. The permission snapshot topic is safe, because the cache compares versions |
| Event contract compatibility | JSON with `.v1` topics, no schema registry | Needs a policy before more consumers depend on each event |
| Redis topology | The refresh-coordinator Lua scripts are not safe under Redis Cluster | Choose Sentinel, as planned in HOW-TO-RUN §4.1, or add hash tags to the keys now |

**Rule for the team:** new modules are built by copying the reference pages, `CustomersPage` and `WarehousesPage` and their APIs. The frontend generators only produce an empty page shell. Settle the five contract decisions above, the Redis choice aside, and apply them to the reference services **before** building more modules. Then add real list and edit-form templates to the generators.

---

## 9. Test results at `861060b`

| Run | Result |
|---|---|
| `dotnet test Company.sln` on the review machine, without Docker | 566 of 605 passed. The 39 failures were all Testcontainers tests that need Docker to start Redis. There were no code failures. |
| The same three projects against a Docker engine (Docker Desktop 29.10, reached over SSH) | **All passed:** BB.Caching.Tests 42 of 42, Notification.IntegrationTests 31 of 31, Web.Bff.Tests 45 of 45. These cover two-pod caching, the SignalR backplane across two hosts, the shared key ring, distributed refresh and the distributed rate limits. |
| **Backend total** | **605 of 605 passed.** |
| Frontend `npm test` | Not run in this round. Round 1 reported 140 of 140 passing. |

Note: the build needed SDK 10.0.404 because of `global.json`. The tests ran from a copy with a relaxed SDK pin; the repository was not changed.

Placeholder test projects still contain a single empty test: the Sales, Inventory and Payments domain tests, the AuthZ and Payments integration tests, and the architecture-test projects of Sales, Inventory and Payments. The platform services (AuthZ, Identity, Audit, BB.*) have substantial tests.
