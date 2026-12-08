using System.ComponentModel;

namespace Identity.Api.Responses;

/// <summary>Answer of <c>DELETE /users/{id}/sessions</c>.</summary>
public sealed record RevokeSessionsResponse([property: Description("How many sessions were still open and are now ended.")] int Revoked);
