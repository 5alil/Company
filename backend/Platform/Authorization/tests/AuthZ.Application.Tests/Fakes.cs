using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Application.Features.UserAccess;
using AuthZ.Application.Features;
using AuthZ.Application.Seeding;
using AuthZ.Contracts.Events;
using AuthZ.Contracts;
using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using BB.Application.Messaging;
using BB.Application.Paging;
using BB.Application.Security;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Application.Tests;

/// <summary>In-memory ports for the Authorization use cases.</summary>
internal sealed class Fakes
{
    public static readonly DateTime T0 = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    public Fakes()
    {
        Snapshots = new PublishEffectivePermissionsSnapshot(Roles, Outbox, Clock);
    }

    public FakeCatalogRepository Catalogs { get; } = new();

    public FakeRoleRepository Roles { get; } = new();

    public FakeUserAccessRepository Users { get; } = new();

    public RecordingOutbox Outbox { get; } = new();

    public FakeClock Clock { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public FakeCurrentUser CurrentUser { get; } = new();

    public FakePublishedSnapshots Published { get; } = new();

    public PublishEffectivePermissionsSnapshot Snapshots { get; }

    public AuthorizationSeed Seed { get; } = new() { AdministratorUserName = "admin" };

    /// <summary>A catalog with the Sales and Inventory permissions, as their manifests would leave it.</summary>
    public Fakes WithBusinessCatalog()
    {
        var sales = Catalog.Create("Sales").Value;
        sales.ApplyManifest("s1", T0, [new("Sales.Customers.View", "View customers", "عرض العملاء"),
            new("Sales.Customers.Manage", "Manage customers", "إدارة العملاء"), new("Sales.Customers.Export", "Export", "تصدير")], T0);
        sales.ApplyManifest("s2", T0.AddMinutes(1), [new("Sales.Customers.View", "View customers", "عرض العملاء"),
            new("Sales.Customers.Manage", "Manage customers", "إدارة العملاء")], T0.AddMinutes(1));
        var inventory = Catalog.Create("Inventory").Value;
        inventory.ApplyManifest("i1", T0, [new("Inventory.Warehouses.View", "View warehouses", "عرض المستودعات"),
            new("Inventory.Warehouses.Manage", "Manage warehouses", "إدارة المستودعات")], T0);
        Catalogs.Add(sales);
        Catalogs.Add(inventory);
        return this;
    }

    public Role AddRole(string name, params string[] permissions)
    {
        var role = Role.Create(name, null, permissions, T0).Value;
        role.ClearDomainEvents();
        Roles.Add(role);
        return role;
    }

    public UserAccessAggregate AddUser(string userName, params Role[] roles)
    {
        var user = UserAccessAggregate.Register(new UserId(Guid.NewGuid()), userName, userName + "@company.local", userName, false, T0);
        foreach (var role in roles)
        {
            user.AssignRole(role.Id, null, T0);
        }

        user.ClearDomainEvents();
        Users.Add(user);
        return user;
    }

    /// <summary>The snapshots queued for <paramref name="userId"/>, oldest first.</summary>
    public IReadOnlyList<EffectivePermissionsSnapshot> SnapshotsOf(Guid userId) =>
        [.. Outbox.Messages
            .Where(m => m.Topic == Topics.EffectivePermissions && m.Key == userId.ToString())
            .Select(m => (EffectivePermissionsSnapshot)m.Event)];
}

internal sealed class FakeCatalogRepository : IPermissionCatalogRepository
{
    public List<Catalog> All { get; } = [];

    public Task<Catalog?> GetAsync(string service, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(c => c.Service == service));

    public Task<IReadOnlyList<Catalog>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Catalog>>([.. All]);

    public Task<IReadOnlySet<string>> GetActiveCodesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(
            All.SelectMany(c => c.Permissions).Where(p => !p.IsDeprecated).Select(p => p.Code).ToHashSet(StringComparer.Ordinal));

    public void Add(Catalog catalog) => All.Add(catalog);
}

internal sealed class FakeRoleRepository : IRoleRepository
{
    public List<Role> All { get; } = [];

    public Task<Role?> GetByIdAsync(RoleId id, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<Role>> GetByIdsAsync(IEnumerable<RoleId> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.ToHashSet();
        return Task.FromResult<IReadOnlyList<Role>>([.. All.Where(r => wanted.Contains(r.Id))]);
    }

    public Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Role>>([.. All]);

    public Task<bool> NameExistsAsync(string normalizedName, RoleId? excludeId, CancellationToken cancellationToken) =>
        Task.FromResult(All.Any(r => r.NormalizedName == normalizedName && r.Id != excludeId));

    public Task<Role?> GetByNameAsync(string normalizedName, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(r => r.NormalizedName == normalizedName));

    public void Add(Role role) => All.Add(role);

    public void Remove(Role role) => All.Remove(role);
}

internal sealed class FakeUserAccessRepository : IUserAccessRepository, IUserAccessReadStore
{
    public List<UserAccessAggregate> All { get; } = [];

    public Task<UserAccessAggregate?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        Task.FromResult(All.SingleOrDefault(u => u.Id == id));

    public Task<IReadOnlyList<UserAccessAggregate>> ListByRoleAsync(RoleId roleId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserAccessAggregate>>([.. All.Where(u => u.HasRole(roleId))]);

    public Task<int> CountActiveWithRoleAsync(RoleId roleId, UserId? excludeId, CancellationToken cancellationToken) =>
        Task.FromResult(All.Count(u => u.IsActive && u.HasRole(roleId) && u.Id != excludeId));

    public Task<IReadOnlyList<UserAccessAggregate>> ListByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserAccessAggregate>>([.. All.Where(u => u.UserName == userName)]);

    public Task<IReadOnlyList<UserAccessAggregate>> ListWithAccessAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserAccessAggregate>>([.. All.Where(u => u.Roles.Count > 0 || u.PermissionsVersion > 0)]);

    public void Add(UserAccessAggregate user) => All.Add(user);

    /// <summary>Filters and pages like the Oracle read store; role names are left empty (not needed by the tests).</summary>
    public Task<PagedResult<UserSummaryDto>> ListAsync(
        string? search, bool? withoutRoles, int page, int pageSize, CancellationToken cancellationToken)
    {
        var matches = All
            .Where(u => search is null || u.UserName.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Where(u => withoutRoles is null || (u.Roles.Count == 0) == withoutRoles)
            .OrderBy(u => u.UserName, StringComparer.Ordinal)
            .ToList();
        var items = matches
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserSummaryDto(
                u.Id.Value, u.UserName, u.Email, u.DisplayName, u.IsActive, u.IsExternal,
                [.. u.RoleIds.Select(r => new RoleRefDto(r.Value, string.Empty))]))
            .ToList();
        return Task.FromResult(new PagedResult<UserSummaryDto>(items, matches.Count, page, pageSize));
    }

    Task<IReadOnlyList<UserSummaryDto>> IUserAccessReadStore.ListByRoleAsync(Guid roleId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Read models are covered against Oracle.");

    public Task<IReadOnlyDictionary<Guid, int>> CountUsersPerRoleAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(
            All.SelectMany(u => u.RoleIds).GroupBy(r => r.Value).ToDictionary(g => g.Key, g => g.Count()));
}

internal sealed record OutboxMessage(string Topic, string Key, object Event);

internal sealed class RecordingOutbox : IOutbox
{
    public List<OutboxMessage> Messages { get; } = [];

    public void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
        where TEvent : class =>
        Messages.Add(new OutboxMessage(topic, key, integrationEvent));
}

internal sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = Fakes.T0.AddHours(1);
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.FromResult(1);
    }
}

internal sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; } = Guid.NewGuid();

    public bool IsAuthenticated => UserId is not null;

    public string? Name => "Admin";

    public string? Email => "admin@company.local";

    public string? UserName => "admin";

    public string? SessionId => "session";
}

internal sealed class FakePublishedSnapshots : IPublishedSnapshots
{
    public bool IsReady { get; set; } = true;

    public Dictionary<Guid, IReadOnlySet<string>> Sets { get; } = [];

    public IReadOnlySet<string>? Get(Guid userId) => Sets.GetValueOrDefault(userId);
}
