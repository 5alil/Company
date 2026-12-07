namespace Inventory.Application.Abstractions;

/// <summary>Abstraction over the system clock.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
