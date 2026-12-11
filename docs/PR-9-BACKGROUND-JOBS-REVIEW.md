# PR 9 review and remediation plan

[Background jobs PR](https://github.com/5alil/Company/pull/9) · Reviewed commit `7ad84f901f0f6fe67a5f4d2a717f74d5134b2c5a` · **Recommendation: request changes.**

Keep the service-owned workers and BFF aggregation. Address the four P1 findings before merge. Findings 2 and 8 can share durable submission infrastructure, but each has its own acceptance test. Findings 2 and 5 cover independent ways of submitting the same operation twice.

## P1 findings

### 1. Route the BFF to the Kubernetes Service port

**Evidence.** The production destinations use port 8080 for both workers. The Helm Service exposes port 80 and forwards traffic to the container's HTTP port. With the checked-in chart values, the BFF cannot reach either worker through its Service, even when the pods are healthy. See [BFF destinations](../backend/BFF/Web.Bff/appsettings.json) around lines 902 and 909 and [Helm Service](../backend/deploy/helm/platform-service/templates/service.yaml) at line 13.

**Fix.** Set the Kubernetes BFF destinations to the worker Service DNS names on port 80. Keep environment-specific addresses for Compose and local development.

**Acceptance test.** Deploy with the supplied Helm values. Through the BFF, retrieve the overview for both workers and submit an authorized management request. Check that the returned status URL resolves through the BFF.

**Status:** fixed in R1_COMMIT. Confirmed, and not only for the workers: every BFF destination in `appsettings.json` used `<name>:8080` (sales, sales-worker, inventory-worker, inventory, identity, authz, audit, notification), while each chart Service listens on 80. `appsettings.json` stays the Compose default (containers on 8080) and `appsettings.Development.json` keeps the localhost ports; the BFF's Helm values (`backend/BFF/deploy/helm/values.yaml`) now override all eight destinations with `ReverseProxy__Clusters__<cluster>__Destinations__primary__Address: http://<service>/`. The jobs overview reads the same YARP cluster addresses. No Helm binary was available locally, so the check is a config test instead of a `helm template` render: `Solution.ArchitectureTests.BffDeployRulesTests.Every_bff_destination_uses_a_chart_service_on_the_service_port_in_kubernetes` reads the env block through the environment-variable configuration provider and requires every `appsettings.json` destination to be overridden with a chart service name on the port of `templates/service.yaml` (fails with `port 8080, the chart's Service listens on 80` when a worker is set back to 8080). `The_compose_defaults_keep_the_container_port` keeps the Compose defaults on the container port. The deployment check through a real cluster is still to do.

### 2. Make accepted submissions recoverable by idempotency key

**Evidence.** The worker calls Hangfire with a new operation ID before the HTTP idempotency filter saves the accepted response. If the process stops after enqueue, a replay after the claim expires can create a second run with a different operation ID. A handler deduplicating by operation ID would see two independent operations. See [StartRun](../backend/BuildingBlocks/BB.Jobs/Management/JobManagementEndpoints.cs) at line 317, [JobScheduler](../backend/BuildingBlocks/BB.Jobs/Scheduling/JobScheduler.cs) and the [HTTP idempotency filter](../backend/BuildingBlocks/BB.Web/Idempotency/IdempotencyEndpointExtensions.cs).

**Fix.** Persist a unique submission for the caller, action and request key, including the request fingerprint and a stable operation ID. Make dispatch recoverable across the boundary between Oracle submission state and Hangfire acceptance. Reconcile an uncertain enqueue before creating more work. Preserve conflict detection for a reused key with different input.

**Acceptance test.** Interrupt the worker after Hangfire accepts the job and before the HTTP response is recorded. Restart, let the claim expire, and replay the same request. Verify one logical run, the same tracking identity, and one business effect.

### 3. Keep future scheduled runs visible and cancellable

**Evidence.** The API accepts a run up to 366 days ahead. History retention defaults to 90 days and treats any sufficiently old, untouched row as a purge candidate. An active scheduled run can disappear from the management API months before Hangfire executes it. Cancel then returns 404 because it looks up the history row first. See [purge predicate](../backend/BuildingBlocks/BB.Jobs/History/JobHistoryStore.cs) at lines 159–162 and [management endpoints](../backend/BuildingBlocks/BB.Jobs/Management/JobManagementEndpoints.cs).

**Fix.** Base normal retention on the completion time of terminal runs. Reconcile suspected orphan records with Hangfire before removing any nonterminal run.

**Acceptance test.** Schedule a run 180 days ahead. Advance the test clock beyond day 90, run the purge, then retrieve and cancel the run through the API. Verify that it never executes. Include an old terminal run to confirm normal retention still works.

### 4. Prevent expiration cleanup from deleting the queue entry of a retried job

**Evidence.** Cleanup selects expired job IDs without locking the job rows. A retry can clear expiration and enqueue a cancelled job after selection. Cleanup deletes the queue entry by job ID and only rechecks expiration when deleting the parent. The parent can survive in Enqueued state with no queue entry. See [DeleteExpiredJobs](../backend/BuildingBlocks/BB.Jobs.OracleStorage/BackgroundProcesses/ExpiredRecordsCleanupProcess.cs) around lines 165–202.

**Fix.** Serialize expiration and requeue on the same job rows. Check eligibility while holding ownership through queue and parent deletion. Use a consistent lock order across both paths.

**Acceptance test.** On Oracle, coordinate cleanup and retry on separate connections at the selection boundary. Accept either complete expiration or a successful retry with a fetchable queue entry. An enqueued parent with no queue entry must fail the test.

**Status:** fixed in R1_COMMIT. Confirmed: the batch selected expired ids without a lock, deleted `JOB_QUEUE` by job id, and rechecked `EXPIRE_AT` only on the parent delete. `ExpiredRecordsCleanupProcess.DeleteExpiredJobs` now locks the candidates' JOB rows with `FOR UPDATE SKIP LOCKED`, rechecking `EXPIRE_AT` under the lock, then deletes their queue rows and the jobs in the same transaction. `OracleWriteOnlyTransaction.Commit` first locks the JOB row of every job it touches, one at a time in ascending id, so a requeue and the cleanup both take JOB before JOB_QUEUE / JOB_STATE / JOB_PARAMETER; `AddToQueue` inserts only for a job that still exists. Tests (Oracle, two connections, a hook at the selection boundary, Hangfire's real state changer for the retry): `CleanupRetryRaceTests.A_retry_after_the_cleanup_selected_the_job_keeps_a_fetchable_queue_entry` (fails on the old logic with `Enqueued with 0 queue rows`) and `A_retry_while_the_cleanup_holds_the_job_waits_and_the_job_expires_completely`. Fork bug 28 in the storage README.

## P2 findings

### 5. Retain the React idempotency key while a request is in progress

**Evidence.** The backend returns HTTP 409 with `Retry-After` for an in-progress claim. Both action hooks clear their key on every 4xx. A user retrying the pending action can send a fresh key and create a second run. See [definition actions](../frontend/src/modules/jobs/features/service-jobs/api/useDefinitionActions.ts) at line 17 and [run actions](../frontend/src/modules/jobs/features/run-details/api/useRunDetailsApi.ts) at line 41.

**Fix.** Give the pending-claim response a stable problem code. Keep the original key for that response and respect the retry delay. Distinguish it from a terminal business conflict, such as trying to cancel a completed run.

**Acceptance test.** Simulate a lost response, an in-progress 409 on replay, and a later accepted response. Assert that all three requests use the same key. A deliberate new action after success should get a new key.

### 6. Serialize recurring schedule reconciliation across replicas

**Evidence.** Each sync reads paused definitions once and applies that snapshot to Hangfire. A starting pod can read an active schedule, a second pod can finish pausing it, and the first pod can subsequently register it again. Operators then see Paused while the job continues to fire. See [RecurringJobRegistrar](../backend/BuildingBlocks/BB.Jobs/Scheduling/RecurringJobRegistrar.cs) at lines 115–121 and [pause and resume](../backend/BuildingBlocks/BB.Jobs/Management/JobManagementEndpoints.cs) around lines 566–572.

**Fix.** Coordinate startup and operator reconciliation across pods. Read the latest desired state under that coordination and retry interrupted synchronization until engine state matches the stored decision.

**Acceptance test.** Overlap startup reconciliation on one replica with a successful pause on another. Verify the definition remains paused in Oracle and absent from the active Hangfire schedules after both calls finish. Verify resume restores the next occurrence.

### 7. Repair divergence between Hangfire state and management history

**Evidence.** The state filter saves history using an independent DbContext before the Hangfire transaction commits. A rollback can leave a transition visible only in history. Conversely, the filter logs a second failed history write and lets Hangfire proceed. Counts, details and action eligibility can then disagree with the engine indefinitely. See [JobHistoryStateFilter](../backend/BuildingBlocks/BB.Jobs/History/JobHistoryStateFilter.cs) at line 71 and [history persistence](../backend/BuildingBlocks/BB.Jobs/History/JobHistoryStore.cs).

**Fix.** Couple the writes transactionally or implement durable, idempotent reconciliation from committed engine transitions. Preserve attempt identity so repair does not inflate attempt counts.

**Acceptance test.** Cover both directions: history succeeds and Hangfire rolls back, then Hangfire commits a terminal transition while history fails. Verify the overview, details and allowed actions converge on the committed state.

### 8. Guarantee an audit trail for accepted operator actions

**Evidence.** Run, retry and cancel take effect before their audit outbox entry is saved. When the save fails, the worker can return 202 and log the error without retaining a durable audit item to replay. See [AuditDoneAsync](../backend/BuildingBlocks/BB.Jobs/Management/JobManagementEndpoints.cs) at lines 662–668.

**Fix.** Persist actor, action, target and correlation identity before dispatch. Correlate the eventual outcome with that intent and deliver the audit record through a recoverable path. Make delivery idempotent.

**Acceptance test.** Interrupt audit delivery after an action is accepted. Restore delivery and confirm one audit entry identifies the actor, action, run and outcome. Recovery must not reapply the business action.

### 9. Refuse newer Oracle schemas before executing migration DDL

**Evidence.** The installer runs migration steps, writes its own version marker and then verifies required objects. An older installer pointed at a newer schema can restamp it as version 3, allowing that build's readiness check to pass. See [OracleSchemaManager](../backend/BuildingBlocks/BB.Jobs.OracleStorage/Schema/OracleSchemaManager.cs) around lines 70–82 and [worker readiness](../backend/BuildingBlocks/BB.Jobs/Hosting/JobStorageSchema.cs).

**Fix.** Read the installed version before the first mutation. Fail immediately when it exceeds the supported version. For supported upgrades, verify the required schema changes before updating the version marker.

**Acceptance test.** Initialize a disposable schema with a higher version and run the older migrator. Assert a clear failure, unchanged schema objects and an unchanged version marker. Also verify a supported upgrade and a second idempotent run.

**Status:** fixed in R1_COMMIT. Confirmed: `EnsureSchemaCreated` ran `MigrateBeforeInstall` and the install DDL, stamped version 3, then verified, and never read the installed version. It now reads the version before the first change and throws `SchemaVersionNotSupportedException` (nothing changed) for a newer or unreadable marker; it verifies every version 3 object and change (tables, sequences, the unique `(JOB_ID, NAME)` index, the `JOB_QUEUE (JOB_ID)` index, column widths, lock columns) before writing the marker. The worker readiness check reports a newer schema as such and no longer suggests `--migrate` for it. Tests: `SchemaVersionGuardTests.A_newer_schema_is_refused_with_its_objects_and_version_marker_unchanged`, `An_unreadable_version_marker_is_refused_unchanged`, `A_supported_upgrade_stamps_the_current_version_and_a_second_run_changes_nothing`, `An_upgrade_that_cannot_complete_keeps_the_old_version_marker`, and `JobsOnOracleTests.Migrate_and_readiness_refuse_a_job_storage_schema_newer_than_this_build`. Fork bug 29 in the storage README.

## Verification from the review

| Check | Result at the reviewed commit |
| --- | --- |
| BB.Jobs.Tests | 77 passed, 19 skipped |
| Web.Bff.Tests filtered to jobs | 34 passed |
| BB.Jobs.OracleStorage.Tests | All 76 skipped because the review run had no Oracle test connection |
| Sales.Worker NuGet advisory check, including transitive dependencies | No known vulnerable packages reported by the configured sources |

The Oracle concurrency findings come from inspection of the code and transaction boundaries. The NuGet check covers package advisories. The locally modified DevDad source also needs direct review and integration coverage. The current [CI workflow](../.github/workflows/ci.yml) permits Oracle-backed tests to skip.

**Merge check.** Run the retention and cleanup-versus-retry regression tests against disposable Oracle schemas and require the CI job to report executed tests. A green run with the Oracle suite skipped leaves both failure modes unverified.
