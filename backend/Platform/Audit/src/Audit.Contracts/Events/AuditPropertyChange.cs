namespace Audit.Contracts.Events;

/// <summary>
/// One recorded value change. <see cref="Property"/> is the property name (<c>Phone</c>), an owned type's property
/// (<c>ShippingAddress.City</c>), a child collection (<c>Roles</c>: an item added when <see cref="OldValue"/> is null,
/// removed when <see cref="NewValue"/> is null) or a child item's property (<c>Roles[7b1c…].AssignedAtUtc</c>).
/// </summary>
public sealed record AuditPropertyChange(string Property, string? OldValue, string? NewValue);
