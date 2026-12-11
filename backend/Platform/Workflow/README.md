# Workflow

The platform's generic business workflow engine. It moves cases through the steps of a versioned definition, gives
tasks to people, runs timers, hands jobs to other services and announces every change on Kafka. It names no host
system: a host's words reach it only as data (definitions, variables, commands).

Same shape as Authorization: the service (`src/Workflow.*`, port 5067, Oracle user `WORKFLOW`), its contracts and
the client package a host references (`src/Platform.Workflow.Client`). Build and test it with `backend/Workflow.slnf`.

The design and the implementation plan are in `docs/WORKFLOW-PLAN.md`; read its section 0 first.
