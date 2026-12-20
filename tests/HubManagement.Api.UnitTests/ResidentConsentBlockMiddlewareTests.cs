using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.HubManagement.Api.Middleware;

namespace HubManagement.Api.UnitTests;

public sealed class ResidentConsentBlockMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_AllowsRequestWithoutBearerToken()
    {
        var nextCalled = false;
        var middleware = new ResidentConsentBlockMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v2/residents/11111111-1111-1111-1111-111111111111/packages";

        await middleware.InvokeAsync(context, CreateSessions(), CreateConsentService(hasCore: false));

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_AllowsConsentStatusWithoutCoreConsent()
    {
        var residentId = Guid.NewGuid();
        var sessions = CreateSessions();
        await sessions.SetSessionAsync("token-1", new ResidentSession(residentId));

        var nextCalled = false;
        var middleware = new ResidentConsentBlockMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = new DefaultHttpContext();
        context.Request.Path = $"/api/v2/residents/{residentId}/consent-status";
        context.Request.Headers.Authorization = "Bearer token-1";

        await middleware.InvokeAsync(context, sessions, CreateConsentService(hasCore: false));

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_BlocksPackagesWhenCoreConsentMissing()
    {
        var residentId = Guid.NewGuid();
        var sessions = CreateSessions();
        await sessions.SetSessionAsync("token-2", new ResidentSession(residentId));

        var nextCalled = false;
        var middleware = new ResidentConsentBlockMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = new DefaultHttpContext();
        context.Request.Path = $"/api/v2/residents/{residentId}/packages";
        context.Request.Headers.Authorization = "Bearer token-2";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, sessions, CreateConsentService(hasCore: false));

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    private static ResidentSessionStore CreateSessions()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new ResidentSessionStore(cache);
    }

    private static ResidentConsentService CreateConsentService(bool hasCore)
    {
        var logs = new Mock<IRepository<ConsentLog>>();
        IReadOnlyList<ConsentLog> result = [];
        if (hasCore)
        {
            result =
            [
                ConsentLog.Create(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    DateTime.UtcNow,
                    "Mobile",
                    "2026-12-18b",
                    "2026-12-18b",
                    coreServiceAccepted: true,
                    marketingAccepted: false,
                    analyticsAccepted: false),
            ];
        }

        logs.Setup(repository => repository.ListAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<ConsentLog, bool>>>(),
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        return new ResidentConsentService(
            logs.Object,
            Options.Create(new ConsentNoticeOptions
            {
                NoticeVersion = "2026-12-18b",
                PolicyVersion = "2026-12-18b",
                PrivacyPolicyUrl = "https://example.test/privacy",
            }));
    }
}
