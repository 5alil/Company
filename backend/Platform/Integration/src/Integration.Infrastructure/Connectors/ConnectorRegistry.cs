using Integration.Application.Abstractions;
using Integration.Connectors.Abstractions;
using Integration.Connectors.Abstractions.Handlers;
using Integration.Connectors.Abstractions.Registration;
using Integration.Connectors.Abstractions.Settings;
using Integration.Contracts.Operations;
using Integration.Domain.Shared;

namespace Integration.Infrastructure.Connectors;

/// <summary>
/// The connectors this host was built with (<c>services.AddConnector&lt;T&gt;()</c>), checked once at start
/// (docs/INTEGRATION-PLAN.md §6): ids valid and unique, every operation part of the contract and listed once, every
/// handler registered for a declared operation (of the right mode), event or query, a sync handler for every declared
/// sync operation, settings schema exportable,
/// secret names unique. <see cref="Validate"/> lists every problem; the start-up check refuses to start on any.
/// </summary>
internal sealed class ConnectorRegistry : IConnectorCatalog
{
    private readonly IReadOnlyList<RegisteredConnector> _registered;
    private readonly Dictionary<string, ConnectorDescriptor> _byId;

    public ConnectorRegistry(IEnumerable<RegisteredConnector> connectors)
    {
        _registered = [.. connectors];
        _byId = _registered
            .GroupBy(c => c.Descriptor.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Descriptor, StringComparer.Ordinal);
        Connectors = [.. _byId.Values.OrderBy(c => c.Id, StringComparer.Ordinal)];
    }

    public IReadOnlyList<ConnectorDescriptor> Connectors { get; }

    public ConnectorDescriptor? Find(string connectorId) => _byId.GetValueOrDefault(connectorId);

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (_registered.Count == 0)
        {
            problems.Add("No connector is registered (services.AddConnector<T>()).");
        }

        foreach (var duplicate in _registered.GroupBy(c => c.Descriptor.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"Connector id '{duplicate.Key}' is registered {duplicate.Count()} times.");
        }

        foreach (var registered in _registered)
        {
            ValidateConnector(registered, problems);
        }

        return problems;
    }

    private static void ValidateConnector(RegisteredConnector registered, List<string> problems)
    {
        var d = registered.Descriptor;
        var name = $"Connector '{d.Id}'";
        if (!Ids.IsValid(d.Id))
        {
            problems.Add($"{name}: the id must be lower case letters, digits, '.' and '-', starting with a letter.");
        }

        if (string.IsNullOrWhiteSpace(d.NameEn) || string.IsNullOrWhiteSpace(d.NameAr) || string.IsNullOrWhiteSpace(d.Vendor) || string.IsNullOrWhiteSpace(d.Version))
        {
            problems.Add($"{name}: names (en, ar), vendor and version are required.");
        }

        if (d.Operations.Count == 0 && d.InboundEvents.Count == 0 && d.InboundQueries.Count == 0)
        {
            problems.Add($"{name}: implements no operation, inbound event or query.");
        }

        foreach (var operation in d.Operations.GroupBy(o => o, StringComparer.Ordinal))
        {
            if (operation.Count() > 1)
            {
                problems.Add($"{name}: operation '{operation.Key}' is listed {operation.Count()} times.");
            }

            if (IntegrationOperations.Find(operation.Key) is null)
            {
                problems.Add($"{name}: operation '{operation.Key}' is not in the contract (IntegrationOperations).");
            }
        }

        Unique(d.SecretNames, $"{name}: secret", problems);
        Unique(d.InboundEvents, $"{name}: inbound event", problems);
        Unique(d.InboundQueries, $"{name}: inbound query", problems);

        try
        {
            _ = SettingsSchema.For(d.SettingsType);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            problems.Add($"{name}: settings type {d.SettingsType.Name} has no usable JSON Schema ({exception.Message})");
        }

        foreach (var handler in registered.Handlers)
        {
            var declared = handler.Kind switch
            {
                HandlerKind.ConnectionTester => handler.Name == HandlerRegistration.TestName,
                HandlerKind.Sync => d.Operations.Contains(handler.Name) && IntegrationOperations.Find(handler.Name)?.Mode == OperationMode.Sync,
                HandlerKind.Async => d.Operations.Contains(handler.Name) && IntegrationOperations.Find(handler.Name)?.Mode == OperationMode.Async,
                HandlerKind.InboundEvent => d.InboundEvents.Contains(handler.Name),
                HandlerKind.InboundQuery => d.InboundQueries.Contains(handler.Name),
                _ => false,
            };
            if (!declared)
            {
                problems.Add($"{name}: a {handler.Kind} handler is registered for '{handler.Name}', which the descriptor does not declare with that mode.");
            }
        }

        // Every declared sync operation has its handler, for the contract's request and result messages (from phase I3;
        // async handlers are required from I4, when the worker runs them).
        foreach (var operation in d.OperationInfos().Where(o => o.Mode == OperationMode.Sync))
        {
            var handler = registered.Handlers.FirstOrDefault(h => h.Kind == HandlerKind.Sync && h.Name == operation.Id);
            if (handler is null)
            {
                problems.Add($"{name}: declares the sync operation '{operation.Id}' but registers no sync handler for it.");
            }
            else if (operation.RequestType is not null && operation.ResultType is not null
                && handler.ServiceType != typeof(ISyncHandler<,>).MakeGenericType(operation.RequestType, operation.ResultType))
            {
                problems.Add($"{name}: the sync handler of '{operation.Id}' must be an ISyncHandler<{operation.RequestType.Name}, {operation.ResultType.Name}>.");
            }
        }

        foreach (var duplicate in registered.Handlers.GroupBy(h => (h.Kind, h.Name)).Where(g => g.Count() > 1))
        {
            problems.Add($"{name}: {duplicate.Count()} {duplicate.Key.Kind} handlers are registered for '{duplicate.Key.Name}'.");
        }
    }

    private static void Unique(IReadOnlyList<string> values, string what, List<string> problems)
    {
        foreach (var value in values.Where(string.IsNullOrWhiteSpace))
        {
            problems.Add($"{what} name is empty.");
        }

        foreach (var duplicate in values.GroupBy(v => v, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"{what} '{duplicate.Key}' is listed {duplicate.Count()} times.");
        }
    }
}
