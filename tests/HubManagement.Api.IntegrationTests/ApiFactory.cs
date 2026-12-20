using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace HubManagement.Api.IntegrationTests;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16.4")
        .WithDatabase("sph_api_it")
        .WithUsername("sph")
        .WithPassword("sph")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7.4")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _redis.StartAsync();
        var connectionString = _postgres.GetConnectionString();
        var redis = _redis.GetConnectionString();
        EnsureIsolated(connectionString);
        Environment.SetEnvironmentVariable("SPH_INTEGRATION_TESTS", "1");
        Environment.SetEnvironmentVariable("DbContextSettings__ConnectionString", connectionString);
        Environment.SetEnvironmentVariable("RedisConnectionString__Redis", redis);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _redis.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = _postgres.GetConnectionString();
        var redis = _redis.GetConnectionString();
        EnsureIsolated(connectionString);

        Environment.SetEnvironmentVariable("SPH_INTEGRATION_TESTS", "1");
        Environment.SetEnvironmentVariable("DbContextSettings__ConnectionString", connectionString);
        Environment.SetEnvironmentVariable("RedisConnectionString__Redis", redis);
        builder.UseEnvironment("Development");
        builder.UseSetting("DbContextSettings:ConnectionString", connectionString);
        builder.UseSetting("RedisConnectionString:Redis", redis);
        builder.UseSetting("ParcelPhotoStorage:Provider", "Local");
        builder.UseSetting("Fast2Sms:Enabled", "false");
        builder.UseSetting("FeatureFlags:SmsOtp", "false");
    }

    private static void EnsureIsolated(string connectionString)
    {
        if (connectionString.Contains("PackageHubRevamp", StringComparison.OrdinalIgnoreCase) ||
            connectionString.Contains("139.59.77.243", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("API integration tests must not use the live PackageHubRevamp database.");
        }
    }
}
