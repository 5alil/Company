using BB.Security;
using Microsoft.AspNetCore.SignalR;

namespace Notification.Api.Hubs;

/// <summary>
/// The SignalR user of a connection = the token's <c>sub</c> (the user id), so <c>Clients.User(userId)</c> reaches every
/// connection of that user on every pod. A Guid is normalised to its <c>D</c> form, the form the forwarder uses.
/// </summary>
internal sealed class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var subject = connection.User?.FindFirst(TokenClaimTypes.Subject)?.Value;
        return Guid.TryParse(subject, out var userId) ? Format(userId) : subject;
    }

    public static string Format(Guid userId) => userId.ToString("D");
}
