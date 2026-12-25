using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Core.UnitTests;

public sealed class ConsentLogTests
{
    [Fact]
    public void Create_AcceptsCoreConsent()
    {
        var log = ConsentLog.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTime.UtcNow,
            "Mobile",
            "2026-12-18b",
            "2026-12-18b",
            coreServiceAccepted: true,
            marketingAccepted: false,
            analyticsAccepted: true);

        Assert.Equal(ConsentLog.ActionAccept, log.Action);
        Assert.True(log.CoreServiceAccepted);
        Assert.True(log.AnalyticsAccepted);
        Assert.Equal("Mobile", log.Channel);
    }

    [Fact]
    public void Create_RejectsAcceptWithoutCoreConsent()
    {
        var error = Assert.Throws<ArgumentException>(() => ConsentLog.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTime.UtcNow,
            "Web",
            "2026-12-18b",
            "2026-12-18b",
            coreServiceAccepted: false,
            marketingAccepted: false,
            analyticsAccepted: false));

        Assert.Equal("coreServiceAccepted", error.ParamName);
    }

    [Fact]
    public void Create_AllowsWithdrawWithoutCoreConsent()
    {
        var log = ConsentLog.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTime.UtcNow,
            "Mobile",
            "2026-12-18b",
            "2026-12-18b",
            coreServiceAccepted: false,
            marketingAccepted: true,
            analyticsAccepted: false,
            ConsentLog.ActionWithdraw);

        Assert.Equal(ConsentLog.ActionWithdraw, log.Action);
        Assert.False(log.CoreServiceAccepted);
    }
}
