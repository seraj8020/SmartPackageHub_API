using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Api;

/// <summary>
/// Forces integration tests onto Testcontainers after Secrets.json is loaded.
/// Secrets are applied after default configuration, so host settings alone cannot override them.
/// </summary>
[ExcludeFromCodeCoverage]
internal static class IntegrationTestHostConfiguration
{
    internal static void Apply(ConfigurationManager configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (!string.Equals(Environment.GetEnvironmentVariable("SPH_INTEGRATION_TESTS"), "1", StringComparison.Ordinal))
        {
            return;
        }

        var connectionString = Environment.GetEnvironmentVariable("DbContextSettings__ConnectionString");
        var redis = Environment.GetEnvironmentVariable("RedisConnectionString__Redis");
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(redis))
        {
            throw new InvalidOperationException(
                "Integration tests must supply isolated database and Redis connection strings.");
        }

        configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["DbContextSettings:ConnectionString"] = connectionString,
            ["RedisConnectionString:Redis"] = redis,
            ["ParcelPhotoStorage:Provider"] = "Local",
            ["Fast2Sms:Enabled"] = "false",
            ["FeatureFlags:SmsOtp"] = "false",
        });

        var effective = configuration["DbContextSettings:ConnectionString"] ?? string.Empty;
        if (effective.Contains("PackageHubRevamp", StringComparison.OrdinalIgnoreCase) ||
            effective.Contains("139.59.77.243", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration tests must not use the live PackageHubRevamp database.");
        }
    }
}
