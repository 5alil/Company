namespace Sales.Application.Features.Customers;

/// <summary>Section <c>Sales:Customers</c> (registered as a singleton by Infrastructure).</summary>
public sealed class CustomerOptions
{
    public const string SectionName = "Sales:Customers";

    /// <summary>
    /// <see cref="TaxNumberVerification.Required"/> (default): a new or changed tax number is checked with the registry
    /// through Integration and nothing is saved without its answer. <see cref="TaxNumberVerification.Off"/>: for
    /// environments without Integration; the tax number is saved as Unverified.
    /// </summary>
    public TaxNumberVerification TaxNumberVerification { get; set; } = TaxNumberVerification.Required;
}

public enum TaxNumberVerification
{
    Required = 1,
    Off = 2,
}
