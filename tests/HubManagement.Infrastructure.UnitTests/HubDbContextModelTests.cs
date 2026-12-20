using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.HubManagement.Infrastructure;

namespace HubManagement.Infrastructure.UnitTests;

public sealed class HubDbContextModelTests
{
    [Fact]
    public void Model_MapsConsentLogsTableAndActionColumn()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(ConsentLog));

        Assert.NotNull(entity);
        Assert.Equal("ConsentLogs", entity!.GetTableName());
        Assert.NotNull(entity.FindProperty(nameof(ConsentLog.Action)));
    }

    [Fact]
    public void Model_MapsResidentsAndSocieties()
    {
        using var context = CreateContext();

        Assert.Equal("Residents", context.Model.FindEntityType(typeof(Resident))!.GetTableName());
        Assert.Equal("Societies", context.Model.FindEntityType(typeof(Society))!.GetTableName());
    }

    [Fact]
    public void Context_ExposesConsentLogsSet()
    {
        using var context = CreateContext();
        Assert.NotNull(context.ConsentLogs);
    }

    private static HubDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HubDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=sph_model_only;Username=unused;Password=unused")
            .Options;
        return new HubDbContext(options);
    }
}
