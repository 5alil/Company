using Integration.Domain.AsyncRequests;
using Integration.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integration.Infrastructure.Persistence.Configurations;

/// <summary>INT_ASYNC_REQUESTS (docs/INTEGRATION-PLAN.md §8, §10). Used from phase I4.</summary>
internal sealed class AsyncRequestConfiguration : IEntityTypeConfiguration<AsyncRequest>
{
    public void Configure(EntityTypeBuilder<AsyncRequest> builder)
    {
        builder.ToTable("INT_ASYNC_REQUESTS", t => t.HasCheckConstraint("CK_INT_ASYNC_REQUESTS_PAYLOAD_JSON", "\"PAYLOAD_JSON\" IS JSON"));
        builder.HasKey(r => r.Id).HasName("PK_INT_ASYNC_REQUESTS");
        builder.Property(r => r.Id).HasColumnName("REQUEST_ID").ValueGeneratedNever();
        builder.Property(r => r.OperationId).HasColumnName("OPERATION_ID").HasMaxLength(Ids.MaxLength).IsRequired();
        builder.Property(r => r.Caller).HasColumnName("CALLER").HasMaxLength(100).IsRequired();
        builder.Property(r => r.CorrelationId).HasColumnName("CORRELATION_ID").HasMaxLength(100);
        builder.Property(r => r.OrderingKey).HasColumnName("ORDERING_KEY").HasMaxLength(200);
        builder.Property(r => r.PayloadJson).HasColumnName("PAYLOAD_JSON").HasColumnType("CLOB").IsRequired();
        builder.Property(r => r.TraceParent).HasColumnName("TRACE_PARENT").HasMaxLength(64);
        builder.Property(r => r.State).HasColumnName("STATE").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Attempts).HasColumnName("ATTEMPTS");
        builder.Property(r => r.NextAttemptAtUtc).HasColumnName("NEXT_ATTEMPT_AT_UTC").AsUtc();
        builder.Property(r => r.LeaseUntilUtc).HasColumnName("LEASE_UNTIL_UTC").AsUtc();
        builder.Property(r => r.ConnectionId).HasColumnName("CONNECTION_ID").HasMaxLength(Ids.MaxLength);
        builder.Property(r => r.LastErrorId).HasColumnName("LAST_ERROR_ID").HasMaxLength(50);
        builder.Property(r => r.LastCallId).HasColumnName("LAST_CALL_ID");
        builder.Property(r => r.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").AsUtc();
        builder.Property(r => r.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC").AsUtc();
        builder.Property(r => r.CompletedAtUtc).HasColumnName("COMPLETED_AT_UTC").AsUtc();

        // The retry pump: due rows by state and time; ordering per key; the dashboard's filters.
        builder.HasIndex(r => new { r.State, r.NextAttemptAtUtc }).HasDatabaseName("IX_INT_ASYNC_STATE_NEXT");
        builder.HasIndex(r => new { r.OrderingKey, r.CreatedAtUtc }).HasDatabaseName("IX_INT_ASYNC_ORDERING");
        builder.HasIndex(r => new { r.Caller, r.CorrelationId }).HasDatabaseName("IX_INT_ASYNC_CALLER_CORR");
    }
}
