using BB.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Tests;

/// <summary>In-memory ports, sharing one call log so tests can check the order of commits and session revocations.</summary>
internal sealed class Fakes
{
    public Fakes()
    {
        UnitOfWork = new FakeUnitOfWork(Calls);
        Sessions = new FakeSessionStore(Calls);
    }

    public List<string> Calls { get; } = [];

    public FakeUserRepository Users { get; } = new();

    public FakePasswordHasher Hasher { get; } = new();

    public RecordingOutbox Outbox { get; } = new();

    public FakeClock Clock { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; }

    public FakeSessionStore Sessions { get; }
}

internal sealed class FakeUserRepository : IUserRepository
{
    public List<User> All { get; } = [];

    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(u => u.Id == id));

    public Task<User?> GetByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(u => u.UserName == normalizedUserName));

    public Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        Task.FromResult(All.Any(u => u.UserName == normalizedUserName));

    public Task<bool> EmailExistsAsync(string normalizedEmail, UserId? excludeId, CancellationToken cancellationToken) =>
        Task.FromResult(All.Any(u => u.Email == normalizedEmail && u.Id != excludeId));

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => Task.FromResult(All.Count > 0);

    public void Add(User user) => All.Add(user);
}

/// <summary>"Hashes" as <c>hashed:password</c>; counts the dummy checks done for unknown users.</summary>
internal sealed class FakePasswordHasher : IPasswordHasher
{
    public int DummyVerifications { get; private set; }

    public bool NextNeedsRehash { get; set; }

    public string Hash(string password) => "hashed:" + password;

    public PasswordVerification Verify(string? passwordHash, string password)
    {
        if (passwordHash is null)
        {
            DummyVerifications++;
            return PasswordVerification.Failed;
        }

        if (passwordHash != Hash(password))
        {
            return PasswordVerification.Failed;
        }

        return NextNeedsRehash ? PasswordVerification.SuccessRehashNeeded : PasswordVerification.Success;
    }
}

internal sealed class RecordingOutbox : IOutbox
{
    public List<(string Topic, string Key, object Event)> Messages { get; } = [];

    public IEnumerable<T> Of<T>() => Messages.Select(m => m.Event).OfType<T>();

    public void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
        where TEvent : class => Messages.Add((topic, key, integrationEvent));
}

internal sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
}

internal sealed class FakeUnitOfWork(List<string> calls) : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        calls.Add("save");
        return Task.FromResult(1);
    }
}

internal sealed class FakeSessionStore(List<string> calls) : ISessionStore
{
    public Dictionary<UserId, List<string>> Open { get; } = [];

    public Task<IReadOnlyList<SessionDto>> ListAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SessionDto>>(
            [.. Open.GetValueOrDefault(userId, []).Select(id => new SessionDto(id, "web-bff", null, "valid"))]);

    public Task<bool> RevokeAsync(UserId userId, string sessionId, CancellationToken cancellationToken)
    {
        calls.Add("revoke:" + sessionId);
        return Task.FromResult(Open.TryGetValue(userId, out var ids) && ids.Remove(sessionId));
    }

    public Task<int> RevokeAllAsync(UserId userId, CancellationToken cancellationToken)
    {
        calls.Add("revoke-all");
        var count = Open.GetValueOrDefault(userId, []).Count;
        Open.Remove(userId);
        return Task.FromResult(count);
    }
}
