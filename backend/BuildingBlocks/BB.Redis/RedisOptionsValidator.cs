using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace BB.Redis;

/// <summary>In Development, missing values get the local defaults (<c>dev</c>, <c>localhost:6379</c>).</summary>
internal sealed class RedisOptionsDevelopmentDefaults(IHostEnvironment environment) : IPostConfigureOptions<RedisOptions>
{
    public void PostConfigure(string? name, RedisOptions options)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(options.Environment))
        {
            options.Environment = RedisOptions.DevelopmentEnvironment;
        }

        foreach (var role in Enum.GetValues<RedisRole>())
        {
            var roleOptions = options.For(role);
            if (string.IsNullOrWhiteSpace(roleOptions.ConnectionString))
            {
                roleOptions.ConnectionString = RedisOptions.DevelopmentConnectionString;
            }
        }
    }
}

/// <summary>
/// Invalid or missing settings stop the service at startup (<c>ValidateOnStart</c>). Required outside Development: the
/// environment prefix, both connection strings, and a password in each. Messages never contain a connection string.
/// </summary>
internal sealed partial class RedisOptionsValidator(IHostEnvironment environment) : IValidateOptions<RedisOptions>
{
    public ValidateOptionsResult Validate(string? name, RedisOptions options)
    {
        var failures = new List<string>();
        var strict = !environment.IsDevelopment();

        if (string.IsNullOrWhiteSpace(options.Environment))
        {
            failures.Add($"{RedisOptions.SectionName}:{nameof(RedisOptions.Environment)} is required outside Development (the key and channel prefix).");
        }
        else if (!EnvironmentPattern().IsMatch(options.Environment))
        {
            failures.Add($"{RedisOptions.SectionName}:{nameof(RedisOptions.Environment)} '{options.Environment}' must be lower case letters, digits and hyphens, starting with a letter.");
        }

        foreach (var role in Enum.GetValues<RedisRole>())
        {
            var key = $"{RedisOptions.SectionName}:{role}:{nameof(RedisRoleOptions.ConnectionString)}";
            var connectionString = options.For(role).ConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                failures.Add($"{key} is required outside Development.");
                continue;
            }

            ConfigurationOptions parsed;
            try
            {
                parsed = ConfigurationOptions.Parse(connectionString);
            }
            catch (ArgumentException)
            {
                // The parser's message may echo the string (and its password): never include it.
                failures.Add($"{key} is not a valid StackExchange.Redis connection string.");
                continue;
            }

            if (parsed.EndPoints.Count == 0)
            {
                failures.Add($"{key} names no endpoint.");
            }

            if (strict && string.IsNullOrEmpty(parsed.Password))
            {
                failures.Add($"{key} needs a password outside Development (password=…).");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex EnvironmentPattern();
}
