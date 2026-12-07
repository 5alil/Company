using Inventory.Application.Abstractions;

namespace Inventory.Infrastructure.Time;

internal sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
