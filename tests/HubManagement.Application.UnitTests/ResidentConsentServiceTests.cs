using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.UnitTests;

public sealed class ResidentConsentServiceTests
{
    private static readonly ConsentNoticeOptions Notice = new()
    {
        NoticeVersion = "2026-12-18b",
        PolicyVersion = "2026-12-18b",
        PrivacyPolicyUrl = "https://example.test/privacy",
    };

    [Fact]
    public async Task GetStatusAsync_RequiresConsentWhenNoLogExists()
    {
        var logs = new Mock<IRepository<ConsentLog>>();
        logs.Setup(repository => repository.ListAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<ConsentLog, bool>>>(),
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = new ResidentConsentService(logs.Object, Options.Create(Notice));
        var status = await service.GetStatusAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(status.ConsentRequired);
        Assert.False(status.CoreServiceAccepted);
        Assert.Null(status.LastAction);
    }

    [Fact]
    public void ValidateAcceptance_RequiresCoreWhenFlagged()
    {
        var service = new ResidentConsentService(Mock.Of<IRepository<ConsentLog>>(), Options.Create(Notice));
        var error = service.ValidateAcceptance(
            new ResidentConsentAcceptanceDto
            {
                CoreService = false,
                NoticeVersion = Notice.NoticeVersion,
                PolicyVersion = Notice.PolicyVersion,
                Channel = "Mobile",
            },
            required: true);

        Assert.Equal("Core mailroom / service consent is required.", error);
    }

    [Fact]
    public void ResolveAction_ReturnsWithdrawUpdateAndAccept()
    {
        var previous = ConsentLog.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTime.UtcNow,
            "Mobile",
            Notice.NoticeVersion,
            Notice.PolicyVersion,
            coreServiceAccepted: true,
            marketingAccepted: false,
            analyticsAccepted: false);

        Assert.Equal(ConsentLog.ActionWithdraw, ResidentConsentService.ResolveAction(previous, coreServiceAccepted: false));
        Assert.Equal(ConsentLog.ActionUpdate, ResidentConsentService.ResolveAction(previous, coreServiceAccepted: true));
        Assert.Equal(ConsentLog.ActionAccept, ResidentConsentService.ResolveAction(null, coreServiceAccepted: true));
    }
}
