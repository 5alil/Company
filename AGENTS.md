# Instructions for AI agents and developers

This repository has one set of engineering rules. **Read them before you write anything**, whatever tool or model you
are:

1. [`docs/knowledge-base/00-CONSTITUTION.md`](docs/knowledge-base/00-CONSTITUTION.md): the binding articles. They win
   over any other document, habit or model preference.
2. [`docs/knowledge-base/README.md`](docs/knowledge-base/README.md): the index. Read the layer files of the area you
   touch (backend, frontend, data, security, messaging, observability, jobs, deployment, testing, workflow).
3. The reference slice for your kind of work (Constitution Article 1.1): Sales → Customers for a full-stack feature.

## Non-negotiable (short form)

- Copy the reference slices; no new pattern, library or folder kind without a written decision.
- One service = one Oracle schema; other services only through `*.Contracts`, Kafka (default) or gRPC via `BB.Grpc`;
  third parties only through the Integration service.
- Layers: Domain → `BB.Domain` only; Application has no EF/ASP.NET/Kafka; endpoints only bind, call the handler, map
  the `Result`.
- Errors are `Result`/`Error` values → RFC 7807 through `ToProblem()`.
- Every endpoint: `.RequirePermission(...)`; creates: `.WithIdempotency()`; updates: `Version` + `Concurrency.Check`.
- Events and realtime messages through the outbox before `SaveChanges`; cache invalidation after it.
- Logs: `ILogger<T>` with message templates, no personal data or secrets.
- Frontend: generators, module boundaries, generated orval clients wrapped in React Query hooks, i18n in Arabic and
  English, logical CSS properties, `<Can>` for show/hide only.
- Never weaken a test, analyzer, lint rule or security check to make a change pass. Never commit secrets.
- Done = `dotnet build` + `dotnet test Company.sln`, `npm run typecheck && npm run lint && npm test && npm run build`
  pass, docs updated, real result reported.

## Implementation plans

Write implementation plans for this project in English so the implementing agent can follow them directly. Shape and
rules: [`docs/knowledge-base/11-WORKFLOW-AND-DEFINITION-OF-DONE.md`](docs/knowledge-base/11-WORKFLOW-AND-DEFINITION-OF-DONE.md) §4.

## Language

Code, comments, documentation, commit messages and plans are in English. Talk to the developer in the language they use.
