using System.Reflection;
using Microsoft.Extensions.Hosting;

namespace BB.Observability;

/// <summary>What every log line says about the process that wrote it (<c>service.*</c>, <c>host.name</c>).</summary>
internal sealed record ServiceInfo(string Name, string Version, string Environment, string HostName)
{
    public static ServiceInfo From(string serviceName, IHostEnvironment environment)
    {
        var assembly = Assembly.GetEntryAssembly();
        var version = assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly?.GetName().Version?.ToString()
            ?? "0.0.0";

        return new ServiceInfo(serviceName, version, environment.EnvironmentName.ToLowerInvariant(), System.Environment.MachineName);
    }
}
