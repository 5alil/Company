namespace Inventory.Application.Abstractions;

/// <summary>Commits the changes of a use case atomically.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
