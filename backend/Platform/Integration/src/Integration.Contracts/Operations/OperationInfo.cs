namespace Integration.Contracts.Operations;

/// <summary>
/// One operation of a capability (docs/INTEGRATION-PLAN.md §3): its stable id <c>&lt;capability&gt;.&lt;operation&gt;</c>
/// (never renamed), its mode and whether it may be retried without a second effect (reads).
/// </summary>
public sealed record OperationInfo(string Id, string CapabilityId, OperationMode Mode, bool Idempotent);
