using BB.Application.Messaging;
using Identity.Contracts;
using Identity.Contracts.IntegrationEvents;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users;

/// <summary>
/// Queues the user integration events (Identity.Contracts) in the outbox. Key = user id: all events of one user go to
/// the same Kafka partition, so consumers (Authorization, Audit) see them in the order they happened.
/// </summary>
internal static class UserIntegrationEvents
{
    public static void EnqueueRegistered(this IOutbox outbox, User u, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Users, u.Id.ToString(), new UserRegistered(u.Id.Value, u.UserName, u.Email, u.DisplayName, u.Source.ToString(), nowUtc));

    public static void EnqueueUpdated(this IOutbox outbox, User u, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Users, u.Id.ToString(), new UserUpdated(u.Id.Value, u.UserName, u.Email, u.DisplayName, nowUtc));

    public static void EnqueueDeactivated(this IOutbox outbox, User u, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Users, u.Id.ToString(), new UserDeactivated(u.Id.Value, nowUtc));

    public static void EnqueueReactivated(this IOutbox outbox, User u, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Users, u.Id.ToString(), new UserReactivated(u.Id.Value, nowUtc));
}
