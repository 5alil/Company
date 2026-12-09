using BB.Application.Caching;
using BB.Application.Messaging;
using Inventory.Application.Abstractions;
using Inventory.Application.Features.Warehouses;
using Inventory.Application.Features.Warehouses.Commands.CreateWarehouse;
using Inventory.Application.Features.Warehouses.Commands.DeleteWarehouse;
using Inventory.Application.Features.Warehouses.Commands.RepublishWarehouses;
using Inventory.Application.Features.Warehouses.Commands.UpdateWarehouse;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Tests;

/// <summary>
/// docs/CACHING-REALTIME-PLAN.md §5 rule 2: every warehouse command invalidates <c>inventory:warehouses</c> after its
/// commit, never before, and not at all when nothing was committed (validation failure, not found, failed save).
/// </summary>
public sealed class WarehouseCacheInvalidationTests
{
    private readonly List<string> _steps = [];
    private readonly FakeWarehouses _warehouses = new();
    private readonly FakeUnitOfWork _unitOfWork;
    private readonly FakeInvalidator _cache;
    private readonly FakeClock _clock = new();
    private readonly FakeOutbox _outbox = new();

    public WarehouseCacheInvalidationTests()
    {
        _unitOfWork = new FakeUnitOfWork(_steps);
        _cache = new FakeInvalidator(_steps);
    }

    [Fact]
    public async Task Create_invalidates_after_the_commit()
    {
        var result = await Create().Handle(new CreateWarehouseCommand("WH-RUH-01", "Riyadh", "Riyadh"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["commit", $"invalidate {WarehouseCache.Tag}"], _steps);
    }

    [Fact]
    public async Task Update_invalidates_after_the_commit()
    {
        var id = _warehouses.Seed("WH-RUH-01");

        var result = await Update().Handle(new UpdateWarehouseCommand(id, "WH-RUH-01", "Riyadh North", "Riyadh"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["commit", $"invalidate {WarehouseCache.Tag}"], _steps);
    }

    [Fact]
    public async Task Delete_invalidates_after_the_commit()
    {
        var id = _warehouses.Seed("WH-RUH-01");

        var result = await Delete().Handle(new DeleteWarehouseCommand(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["commit", $"invalidate {WarehouseCache.Tag}"], _steps);
    }

    [Fact]
    public async Task Republish_invalidates_after_the_commit()
    {
        _warehouses.Seed("WH-RUH-01");

        await new RepublishWarehousesCommandHandler(_warehouses, _outbox, _unitOfWork, _clock, _cache)
            .Handle(new RepublishWarehousesCommand(), CancellationToken.None);

        Assert.Equal(["commit", $"invalidate {WarehouseCache.Tag}"], _steps);
    }

    [Fact]
    public async Task A_failed_save_does_not_invalidate()
    {
        _unitOfWork.Fail = new InvalidOperationException("ORA-00001: unique constraint violated");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Create().Handle(new CreateWarehouseCommand("WH-RUH-01", "Riyadh", "Riyadh"), CancellationToken.None));

        Assert.Equal(["commit failed"], _steps);
    }

    [Fact]
    public async Task Rejected_commands_do_not_invalidate()
    {
        _warehouses.Seed("WH-RUH-01");

        var invalid = await Create().Handle(new CreateWarehouseCommand("", "", ""), CancellationToken.None);
        var taken = await Create().Handle(new CreateWarehouseCommand("WH-RUH-01", "Riyadh", "Riyadh"), CancellationToken.None);
        var missing = await Update().Handle(new UpdateWarehouseCommand(Guid.NewGuid(), "WH-X", "X", "X"), CancellationToken.None);
        var missingDelete = await Delete().Handle(new DeleteWarehouseCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(invalid.IsFailure && taken.IsFailure && missing.IsFailure && missingDelete.IsFailure);
        Assert.Empty(_steps);
    }

    private CreateWarehouseCommandHandler Create() => new(_warehouses, _outbox, _unitOfWork, _clock, _cache);

    private UpdateWarehouseCommandHandler Update() => new(_warehouses, _outbox, _unitOfWork, _clock, _cache);

    private DeleteWarehouseCommandHandler Delete() => new(_warehouses, _outbox, _unitOfWork, _clock, _cache);

    private sealed class FakeWarehouses : IWarehouseRepository
    {
        private readonly List<Warehouse> _items = [];

        public Guid Seed(string code)
        {
            var warehouse = Warehouse.Create(code, "Name", "Location", DateTime.UtcNow).Value;
            _items.Add(warehouse);
            return warehouse.Id.Value;
        }

        public Task<Warehouse?> GetByIdAsync(WarehouseId id, CancellationToken cancellationToken) =>
            Task.FromResult(_items.FirstOrDefault(w => w.Id == id));

        public Task<bool> CodeExistsAsync(string code, WarehouseId? excludeId, CancellationToken cancellationToken) =>
            Task.FromResult(_items.Any(w => w.Code == code && w.Id != excludeId));

        public Task<IReadOnlyList<Warehouse>> ListAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Warehouse>>([.. _items]);

        public void Add(Warehouse warehouse) => _items.Add(warehouse);

        public void Remove(Warehouse warehouse) => _items.Remove(warehouse);
    }

    private sealed class FakeUnitOfWork(List<string> steps) : IUnitOfWork
    {
        public Exception? Fail { get; set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (Fail is not null)
            {
                steps.Add("commit failed");
                throw Fail;
            }

            steps.Add("commit");
            return Task.FromResult(1);
        }
    }

    private sealed class FakeInvalidator(List<string> steps) : ICacheInvalidator
    {
        public Task InvalidateAsync(params string[] tags)
        {
            steps.AddRange(tags.Select(tag => $"invalidate {tag}"));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeClock : IClock
    {
        public DateTime UtcNow => new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FakeOutbox : IOutbox
    {
        public void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
            where TEvent : class
        {
        }
    }
}
