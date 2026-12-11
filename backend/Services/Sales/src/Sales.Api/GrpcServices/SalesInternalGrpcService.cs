using BB.Security.ServiceCallers;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Sales.Contracts.Internal.V1;

namespace Sales.Api.GrpcServices;

/// <summary>
/// <c>sales.internal.v1.SalesInternal</c> (docs/INTEGRATION-PLAN.md §5, §16): Sales' internal gRPC API for other
/// services. Mapped on the gRPC port only, for service tokens with the <c>sales.internal</c> scope (Program.cs).
/// </summary>
public sealed class SalesInternalGrpcService(TimeProvider time) : SalesInternal.SalesInternalBase
{
    /// <summary>The scope every method of this service requires.</summary>
    public const string Scope = "sales.internal";

    private static readonly string Pod = Environment.MachineName;

    public override Task<PingResponse> Ping(PingRequest request, ServerCallContext context) =>
        Task.FromResult(new PingResponse
        {
            Pod = Pod,
            Caller = context.GetHttpContext().User.FindFirst(ServiceCallerDefaults.ClientIdClaim)?.Value ?? string.Empty,
            ServedAt = Timestamp.FromDateTimeOffset(time.GetUtcNow()),
            Note = request.Note,
        });
}
