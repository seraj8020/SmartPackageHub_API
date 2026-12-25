using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Infrastructure.IntegrationTests;

public sealed class ConsentLogPersistenceTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _fixture;

    public ConsentLogPersistenceTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Migrate_CreatesConsentLogsWithActionColumn()
    {
        await using var context = _fixture.CreateContext();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        if (command.Connection!.State != System.Data.ConnectionState.Open)
            await command.Connection.OpenAsync();

        command.CommandText =
            """
            SELECT COUNT(*)
            FROM information_schema.columns
            WHERE table_name = 'ConsentLogs' AND column_name = 'Action'
            """;
        var count = Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task SaveChanges_PersistsConsentLogAction()
    {
        await using var context = _fixture.CreateContext();
        var society = Society.Create(
            "Integration Society",
            Address.Create(new AddressData
            {
                street = "Test Street",
                city = "Bengaluru",
                state = "KA",
                zipCode = "560001",
                country = "India",
            }),
            "it@example.com",
            "9000000001");
        var user = User.Create(
            "it.resident",
            ContactInfo.Create("it.resident@example.com"),
            Role.Create(RoleType.Resident),
            phoneNumber: "9000000001");
        var resident = Resident.Create(
            society.Id,
            user.Id,
            "Integration Resident",
            "9000000001",
            "A",
            "101",
            isMember: true,
            picUrl: null,
            isActive: true);
        var log = ConsentLog.Create(
            resident.Id,
            user.Id,
            society.Id,
            DateTime.UtcNow,
            "Mobile",
            "2026-12-18b",
            "2026-12-18b",
            coreServiceAccepted: true,
            marketingAccepted: false,
            analyticsAccepted: false);

        context.Societies.Add(society);
        context.Users.Add(user);
        context.Residents.Add(resident);
        context.ConsentLogs.Add(log);
        await context.SaveChangesAsync();

        await using var read = _fixture.CreateContext();
        var stored = await read.ConsentLogs.SingleAsync(item => item.Id == log.Id);
        Assert.Equal(ConsentLog.ActionAccept, stored.Action);
        Assert.True(stored.CoreServiceAccepted);
    }

    [Fact]
    public async Task ConnectionString_IsIsolatedFromLiveDatabase()
    {
        PostgresFixture.EnsureIsolatedDatabase(_fixture.ConnectionString);
        await using var context = _fixture.CreateContext();
        Assert.Equal("sph_infra_it", context.Database.GetDbConnection().Database);
    }
}
