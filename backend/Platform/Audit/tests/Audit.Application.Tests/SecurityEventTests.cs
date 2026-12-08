using System.Diagnostics;
using Audit.Application.IntegrationEventHandlers.Identity;
using Audit.Domain.AuditRecords.Enums;
using Identity.Contracts.SecurityEvents;
using Keys = Audit.Application.IntegrationEventHandlers.Identity.SecurityEventsHandler.DetailKeys;

namespace Audit.Application.Tests;

public class SecurityEventTests
{
    private readonly Fakes _f = new();

    private SecurityEventsHandler Handler() => new(_f.Records, _f.Users, _f.Clock);

    [Fact]
    public async Task A_failed_sign_in_of_a_known_user_names_the_user_and_the_reason()
    {
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");
        _f.Clock.UtcNow = Fakes.T0.AddSeconds(2);

        await Handler().HandleAsync(new SignInFailed(ahmed.Id.Value, "ahmed", "InvalidCredentials", Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(AuditCategory.Security, record.Category);
        Assert.Equal("Identity", record.Service);
        Assert.Equal(nameof(SignInFailed), record.Action);
        Assert.Equal(("User", ahmed.Id.Value.ToString(), "ahmed"), (record.Entity.Type, record.Entity.Id, record.Entity.Label));
        Assert.Equal((ActorType.User, ahmed.Id.Value, "Ahmed Ali"), (record.Actor.Type, record.Actor.UserId, record.Actor.Name));
        Assert.Equal("InvalidCredentials", record.Details[Keys.Reason]);
        Assert.Equal(Fakes.T0, record.OccurredAtUtc);
        Assert.Equal(Fakes.T0.AddSeconds(2), record.ReceivedAtUtc);
        Assert.Empty(record.Changes);
    }

    [Fact]
    public async Task A_failed_sign_in_with_an_unknown_user_name_is_anonymous_and_keeps_the_attempted_name()
    {
        await Handler().HandleAsync(new SignInFailed(null, "no-such-user", "InvalidCredentials", Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Null(record.Entity.Id);
        Assert.Equal("no-such-user", record.Entity.Label);
        Assert.Equal((ActorType.Anonymous, (Guid?)null, "no-such-user"), (record.Actor.Type, record.Actor.UserId, record.Actor.Name));
        Assert.Equal("no-such-user", record.Details[Keys.UserName]);
    }

    [Fact]
    public async Task The_record_has_the_trace_of_the_request_as_correlation_id()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");

        // The consumer handles the event inside the producer's trace (its traceparent header).
        using (var message = new Activity("consume").SetParentId($"00-{traceId}-00f067aa0ba902b7-01").Start())
        {
            await Handler().HandleAsync(new SignInFailed(null, "no-such-user", "InvalidCredentials", Fakes.T0), default);
            await Handler().HandleAsync(new SignInFailed(ahmed.Id.Value, "ahmed", "InvalidCredentials", Fakes.T0), default);
        }

        await Handler().HandleAsync(new SignInFailed(null, "outside", "InvalidCredentials", Fakes.T0), default);

        var records = _f.Records.All.ToList();
        Assert.Equal(traceId, records[0].CorrelationId);
        Assert.Equal(traceId, records[1].CorrelationId);
        Assert.Null(records[2].CorrelationId);
    }

    [Fact]
    public async Task A_lockout_records_until_when()
    {
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");
        var until = Fakes.T0.AddMinutes(15);

        await Handler().HandleAsync(new UserLockedOut(ahmed.Id.Value, "ahmed", until, Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(nameof(UserLockedOut), record.Action);
        Assert.Equal(ahmed.Id.Value, record.Actor.UserId);
        Assert.Equal("2026-12-08T09:15:00.0000000Z", record.Details[Keys.LockedUntilUtc]);
    }

    [Fact]
    public async Task A_user_unknown_to_the_copy_falls_back_to_the_name_in_the_event()
    {
        var id = Guid.NewGuid();

        await Handler().HandleAsync(new SignInSucceeded(id, "sara", "pwd", Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal("sara", record.Actor.Name);
        Assert.Equal("pwd", record.Details[Keys.Method]);
    }

    [Fact]
    public async Task A_password_reset_by_an_administrator_has_an_unknown_actor_and_the_users_name_from_the_copy()
    {
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");

        await Handler().HandleAsync(new PasswordChanged(ahmed.Id.Value, ByAdministrator: true, Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(ActorType.Unknown, record.Actor.Type);
        Assert.Null(record.Actor.UserId);
        Assert.Equal("ahmed", record.Entity.Label);
        Assert.Equal("true", record.Details[Keys.ByAdministrator]);
    }

    [Fact]
    public async Task A_users_own_password_change_is_done_by_that_user()
    {
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");

        await Handler().HandleAsync(new PasswordChanged(ahmed.Id.Value, ByAdministrator: false, Fakes.T0), default);

        Assert.Equal((ActorType.User, ahmed.Id.Value), (_f.Records.All[0].Actor.Type, _f.Records.All[0].Actor.UserId));
    }

    [Theory]
    [InlineData("SessionExpired", ActorType.System)]
    [InlineData("Administrator", ActorType.Unknown)]
    [InlineData("UserDisabled", ActorType.Unknown)]
    public async Task An_ended_session_is_done_by_the_platform_only_when_it_expired(string reason, ActorType expected)
    {
        var ahmed = _f.AddUser("ahmed", "Ahmed Ali");

        await Handler().HandleAsync(new SessionRevoked(ahmed.Id.Value, "sid-1", reason, Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(expected, record.Actor.Type);
        Assert.Equal(reason, record.Details[Keys.Reason]);
        Assert.Equal("sid-1", record.Details[Keys.SessionId]);
    }

    [Fact]
    public async Task Overlong_values_are_cut_not_refused()
    {
        var longName = new string('x', 1000);

        await Handler().HandleAsync(new SignInFailed(null, longName, "InvalidCredentials", Fakes.T0), default);

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(300, record.Actor.Name!.Length);
        Assert.EndsWith("…", record.Actor.Name);
        Assert.Equal(500, record.Details[Keys.UserName]!.Length);
    }
}
