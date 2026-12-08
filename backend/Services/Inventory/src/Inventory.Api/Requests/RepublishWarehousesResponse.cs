using System.ComponentModel;

namespace Inventory.Api.Requests;

/// <summary>Body of the republish response.</summary>
[Description("How many warehouse events were queued for Kafka.")]
public sealed record RepublishWarehousesResponse([property: Description("Number of events queued.")] int Queued);
