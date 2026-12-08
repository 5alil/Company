using System.ComponentModel;

namespace AuthZ.Api.Requests;

/// <summary>Body of <c>POST /users/{id}/roles</c>.</summary>
public sealed record AssignRoleRequest([property: Description("Id of the role to give the user.")] Guid RoleId);
