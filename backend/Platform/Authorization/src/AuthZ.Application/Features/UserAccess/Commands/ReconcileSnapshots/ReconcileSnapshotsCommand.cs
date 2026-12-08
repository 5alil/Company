namespace AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;

/// <summary>
/// Startup check, once the snapshot topic has been read: publish a snapshot for every user whose latest snapshot in the
/// topic is missing or does not match their access in the database (for example after the topic was recreated).
/// </summary>
public sealed record ReconcileSnapshotsCommand;
