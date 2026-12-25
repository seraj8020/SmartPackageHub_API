using Microsoft.EntityFrameworkCore;
using SmartPackageHub.HubManagement.Infrastructure;
using Testcontainers.PostgreSql;

namespace HubManagement.Infrastructure.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16.4")
        .WithDatabase("sph_infra_it")
        .WithUsername("sph")
        .WithPassword("sph")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        EnsureIsolatedDatabase(ConnectionString);
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    public HubDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HubDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new HubDbContext(options);
    }

    internal static void EnsureIsolatedDatabase(string connectionString)
    {
        if (connectionString.Contains("PackageHubRevamp", StringComparison.OrdinalIgnoreCase) ||
            connectionString.Contains("139.59.77.243", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Integration tests must not use the live PackageHubRevamp database.");
        }
    }
}
