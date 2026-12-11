using Integration.Contracts.V1;

namespace Platform.Integration.Client;

/// <summary>
/// Integration's capabilities for a business service (docs/INTEGRATION-PLAN.md §7), one typed facade per capability.
/// Register with <c>services.AddPlatformIntegrationClient(configuration)</c>.
/// </summary>
public interface IIntegrationClient
{
    IPartyVerificationClient PartyVerification { get; }
}

/// <summary>Capability <c>party-verification</c>.</summary>
public interface IPartyVerificationClient
{
    /// <summary>
    /// <c>party-verification.verify</c> (sync, idempotent): waits for the registry. Continue only when
    /// <see cref="IntegrationResult{T}.IsSuccess"/>; <c>Value.IsValid = false</c> means the registry does not know the number.
    /// </summary>
    Task<IntegrationResult<VerifyPartyResult>> VerifyAsync(VerifyRequest request, CancellationToken cancellationToken);

    /// <inheritdoc cref="VerifyAsync(VerifyRequest, CancellationToken)"/>
    Task<IntegrationResult<VerifyPartyResult>> VerifyAsync(VerifyRequest request, InvokeOptions options, CancellationToken cancellationToken);
}
