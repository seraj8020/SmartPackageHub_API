using HubManagement.Application.Auth.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartPackageHub.HubManagement.Api.Auth;
using SmartPackageHub.HubManagement.Api.Middleware;

namespace HubManagement.Api.UnitTests;

public sealed class DefaultDenySessionMiddlewareTests
{
    [Theory]
    [InlineData("GET", "/healthz")]
    [InlineData("GET", "/liveness")]
    [InlineData("GET", "/api/v2/consent/notice")]
    [InlineData("GET", "/api/v2/societies")]
    [InlineData("POST", "/api/v2/auth/staff/login")]
    [InlineData("POST", "/api/v2/auth/resident/otp/request")]
    [InlineData("POST", "/api/v2/residents/addresident")]
    [InlineData("POST", "/api/v2/webhooks/fast2sms")]
    [InlineData("OPTIONS", "/api/v2/intake/confirm")]
    public void Catalog_AllowsAnonymousPublicRoutes(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;

        Assert.True(ApiEndpointAccessCatalog.IsPublic(context.Request));
    }

    [Theory]
    [InlineData("POST", "/api/v2/intake/confirm")]
    [InlineData("GET", "/api/v2/societies/11111111-1111-1111-1111-111111111111/packages")]
    [InlineData("POST", "/api/v2/packages")]
    [InlineData("GET", "/api/v2/features")]
    [InlineData("GET", "/api/v2/support/faqs")]
    public void Catalog_RequiresSessionForBusinessRoutes(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;

        Assert.False(ApiEndpointAccessCatalog.IsPublic(context.Request));
    }

    [Fact]
    public async Task InvokeAsync_AllowsPublicSocietyListWithoutToken()
    {
        var nextCalled = false;
        var middleware = new DefaultDenySessionMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("GET", "/api/v2/societies");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_RejectsIntakeWithoutSession()
    {
        var nextCalled = false;
        var middleware = new DefaultDenySessionMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("POST", "/api/v2/intake/confirm");

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_AllowsIntakeWithStaffSession()
    {
        await using var services = CreateServices();
        var staffSessions = services.GetRequiredService<StaffSessionStore>();
        await staffSessions.SetSessionAsync(
            "staff-token",
            new StaffSession(Guid.NewGuid(), "Staff", [Guid.NewGuid()]));

        var nextCalled = false;
        var middleware = new DefaultDenySessionMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("POST", "/api/v2/intake/confirm", services);
        context.Request.Headers.Authorization = "Bearer staff-token";

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.Equal(ApiSessionKind.StaffOrAdmin, context.Items[ApiSessionAccess.SessionKindItemKey]);
    }

    [Fact]
    public async Task InvokeAsync_RejectsIntakeWithUnknownToken()
    {
        var nextCalled = false;
        var middleware = new DefaultDenySessionMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("POST", "/api/v2/intake/confirm");
        context.Request.Headers.Authorization = "Bearer missing-token";

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    private static DefaultHttpContext CreateContext(string method, string path, IServiceProvider? services = null)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = services ?? CreateServices(),
        };
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDistributedCache>(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        services.AddSingleton<IMemoryCache>(new MemoryCache(new MemoryCacheOptions()));
        services.AddSingleton<StaffSessionStore>();
        services.AddSingleton<ResidentSessionStore>();
        services.AddSingleton<PlatformAdminSessionStore>();
        return services.BuildServiceProvider();
    }
}
