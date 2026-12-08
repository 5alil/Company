namespace AuthZ.Application.Abstractions;

/// <summary>Commits the changes of a use case atomically (with the outbox rows it queued).</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
