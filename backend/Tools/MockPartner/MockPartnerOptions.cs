namespace MockPartner;

/// <summary>Section <c>MockPartner</c>.</summary>
internal sealed class MockPartnerOptions
{
    public const string SectionName = "MockPartner";

    /// <summary>The key callers send in <c>X-Api-Key</c> (a throwaway development value).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>How long "slow" answers take (test numbers ending 999, mode <c>slow</c>).</summary>
    public TimeSpan SlowDelay { get; set; } = TimeSpan.FromSeconds(30);
}
