# Company AI knowledge base and engineering rules

This folder is the **single source of truth for how code is written in Company**: backend, frontend, data, security,
messaging, observability, jobs, deployment, testing and process. Every developer and every AI agent (Claude, Codex,
Copilot, Cursor or any other) follows it, so that the code written by many people and many models reads as if one team
wrote it.

- The rules are taken from the code as it is on `main`, from its reference slices, its architecture tests and its
  design plans. Each rule names the file that shows it and, where one exists, the test that enforces it.
- Written in English (like all code and documentation of the repository). Talk to the developer in their own language.
- [`AGENTS.md`](../../AGENTS.md) and [`CLAUDE.md`](../../CLAUDE.md) at the root point every AI tool here.

---

## 1. Files

| # | File | Read it when you |
|---|---|---|
| 00 | [CONSTITUTION](00-CONSTITUTION.md) | **Always, first.** The binding articles; it wins over everything else |
| 01 | [ARCHITECTURE](01-ARCHITECTURE.md) | add a service or a dependency, need the map, ports, ownership, communication standard, stack |
| 02 | [BACKEND](02-BACKEND.md) | write .NET code: service skeleton, naming, C# style, Domain, Application, Infrastructure, Api, `Program.cs` |
| 03 | [DATA-AND-PERSISTENCE](03-DATA-AND-PERSISTENCE.md) | touch Oracle, EF mappings, reads, migrations, transactions, caching, audit |
| 04 | [SECURITY-AND-PERMISSIONS](04-SECURITY-AND-PERMISSIONS.md) | add an endpoint or a permission, call another service, handle a secret |
| 05 | [MESSAGING-AND-INTEGRATION](05-MESSAGING-AND-INTEGRATION.md) | publish or consume Kafka events, push realtime, call gRPC, reach a third party |
| 06 | [FRONTEND](06-FRONTEND.md) | write React code: modules, features, API hooks, forms, UI, permissions, i18n/RTL, styles, tests |
| 07 | [OBSERVABILITY](07-OBSERVABILITY.md) | log, handle errors, add metrics, alerts, health checks |
| 08 | [BACKGROUND-JOBS](08-BACKGROUND-JOBS.md) | add scheduled or on-demand work |
| 09 | [DEPLOYMENT-AND-CONFIG](09-DEPLOYMENT-AND-CONFIG.md) | add a deployable or a setting, change Docker, Helm, Kafka-as-code, CI |
| 10 | [TESTING-AND-QUALITY](10-TESTING-AND-QUALITY.md) | write tests, review a change, need the list of enforced rules |
| 11 | [WORKFLOW-AND-DEFINITION-OF-DONE](11-WORKFLOW-AND-DEFINITION-OF-DONE.md) | branch, commit, plan, open a PR, decide whether you are done; AI agent protocol |
| 12 | [RECIPES](12-RECIPES.md) | need the ordered steps for a feature, a service, an event, a gRPC call, a job, a screen |

## 2. How to use it

**An AI agent at the start of every task:**

1. Read [00-CONSTITUTION.md](00-CONSTITUTION.md).
2. Read the files of the table above that match the task (a full-stack feature: 02, 03, 04, 06, 12-A).
3. Open the reference slice named in Constitution Article 1.1 and copy its shape.
4. Follow [11 §7](11-WORKFLOW-AND-DEFINITION-OF-DONE.md#7-rules-for-ai-agents-in-addition-to-constitution-article-13)
   and finish with the [definition of done](11-WORKFLOW-AND-DEFINITION-OF-DONE.md#6-definition-of-done).

**A developer joining the team:** read 00, 01, then the layer you work on, then run the reference examples
(root [README](../../README.md#getting-started)).

**A reviewer:** [10 §6](10-TESTING-AND-QUALITY.md#6-review-checklist-what-a-reviewer-human-or-ai-checks).

```mermaid
flowchart TD
    C[00 Constitution<br/>binding articles] --> A[01 Architecture]
    A --> B[02 Backend]
    A --> F[06 Frontend]
    B --> D[03 Data & persistence]
    B --> S[04 Security & permissions]
    B --> M[05 Messaging & integration]
    B --> J[08 Background jobs]
    B --> O[07 Observability]
    F --> S
    D --> P[09 Deployment & config]
    M --> P
    O --> P
    P --> T[10 Testing & quality]
    T --> W[11 Workflow & done]
    W --> R[12 Recipes]
```

## 3. Order of authority

1. [00-CONSTITUTION.md](00-CONSTITUTION.md).
2. The other files of this folder.
3. The architecture, deploy-rule and contract tests (they enforce 1 and 2).
4. The design plans in `docs/*-PLAN.md` (history and reasons; their "As built" notes describe the code).
5. `backend/README.md`, `frontend/README.md`, `HOW-TO-RUN.md`, `SCAFFOLD-REVIEW.md` (how to run and where things are).
6. Comments in the code.

When two of them disagree, the higher one wins, and the lower one is fixed in the same pull request
(Constitution 12.3).

## 4. Where the rules come from

| Topic | Source documents |
|---|---|
| Sign-in, permissions | [AUTH-PLAN.md](../AUTH-PLAN.md) |
| Audit trail | [AUDIT-PLAN.md](../AUDIT-PLAN.md) |
| Logs, error id | [LOGGING-PLAN.md](../LOGGING-PLAN.md) |
| Cache, realtime, many pods | [CACHING-REALTIME-PLAN.md](../CACHING-REALTIME-PLAN.md) |
| Metrics, alerts | [METRICS.md](../METRICS.md) |
| Event changes | [EVENT-COMPATIBILITY.md](../EVENT-COMPATIBILITY.md) |
| Background jobs | [BACKGROUND-JOBS-PLAN.md](../BACKGROUND-JOBS-PLAN.md) |
| Third parties, gRPC standard | [INTEGRATION-PLAN.md](../INTEGRATION-PLAN.md) |
| Workflow engine | [WORKFLOW-PLAN.md](../WORKFLOW-PLAN.md), [WORKFLOW-STATUS.md](../WORKFLOW-STATUS.md) |
| Production readiness | [ROUND2-FIXES.md](../ROUND2-FIXES.md), [ROUND3-FIXES.md](../ROUND3-FIXES.md), [PLATFORM-CHALLENGES.md](../PLATFORM-CHALLENGES.md) |

## 5. Known gaps between the rules and the code

Found while writing this knowledge base (2026-12-12, `main` at `1fc55c0`). They are not new rules: they are places where
the code or another document does not yet match the rules. Fix each in its own pull request and remove its row.

| # | Gap | Rule |
|---|---|---|
| G1 | The Helm values comments and the chart README name the Redis secret keys `Redis__Configuration` / `Redis__Password`; the code (`BB.Redis/RedisOptions.cs`) and HOW-TO-RUN use `Redis__Environment`, `Redis__Cache__ConnectionString`, `Redis__Coordination__ConnectionString` | 09 §4 |
| G2 | The CI `images` matrix does not build `integration-api`, `integration-worker`, `integration-gateway` | 09 §7 |
| G3 | `Sales/deploy/Dockerfile` exposes only 8080 although Sales serves gRPC on 8081 (Integration's exposes both) | 09 §1 |
| G4 | The chart README's service table omits the three `integration-*` releases | 09 §8 |
| G5 | No `helm lint` / `helm template` step in CI | 09 §3 |
| G6 | No test checks that `appsettings.json` files carry no secret values (all of them are clean today) | 06 §12, 09 §4 |
| G7 | `npm run generate:feature -- <m> <f> action` creates no test file; `integrations/features/catalog` has no test | 06 §13 |
| G8 | `useCustomersQuery` ignores the `staleTime` returned by `useRealtimeTopic` (`useWarehousesQuery` uses it) | 06 §6 |
| G9 | `modules/jobs/shared/api/jobsOverview.ts` calls `httpRequest` by hand because Web.Bff publishes no OpenAPI document for `/jobs/overview`: the one accepted exception to "generated clients only" until it does | 06 §5 |
| G10 | `frontend/eslint.config.js` names `src/shared/auth/crypto.ts`, which does not exist | 06 §4 |
| G11 | The root README "Services" table and "Project status" still describe Workflow as scaffolded with no endpoint; see [WORKFLOW-STATUS.md](../WORKFLOW-STATUS.md) for the real state | 11 §6 |
| G12 | `Sales.Contracts/Topics.cs` is an empty non-static placeholder with a TODO (Inventory's is `static class` with constants) | 05 §2 |
| G13 | `frontend/README.md` "Differences" item 7 says `src/test/msw/browser.ts` is missing; the file exists | — |
| G14 | Payments is a scaffold with no Helm values file | 09 §8 |
