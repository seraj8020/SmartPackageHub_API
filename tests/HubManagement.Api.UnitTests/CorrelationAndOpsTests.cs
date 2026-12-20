using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SmartPackageHub.HubManagement.Api.Diagnostics;
using SmartPackageHub.HubManagement.Api.Middleware;

namespace HubManagement.Api.UnitTests;

public sealed class CorrelationAndOpsTests
{
    [Fact]
    public void IsSafe_RejectsShortOrUnsafeValues()
    {
        Assert.False(CorrelationId.IsSafe("short"));
        Assert.False(CorrelationId.IsSafe("bad id value"));
        Assert.False(CorrelationId.IsSafe("inject\nlog"));
        Assert.True(CorrelationId.IsSafe("req-12345678"));
    }

    [Fact]
    public async Task CorrelationMiddleware_ReturnsCallerIdAndCountsServerErrors()
    {
        var counter = new OperationalErrorCounter();
        var middleware = new CorrelationIdMiddleware(
            context =>
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Task.CompletedTask;
            },
            counter);
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationId.HeaderName] = "caller-1234";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal("caller-1234", context.TraceIdentifier);
        Assert.Equal("caller-1234", CorrelationId.Resolve(context));
        Assert.Equal(1, counter.CountSince(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public async Task UnhandledExceptionHandler_HidesExceptionTextAndReturnsTraceId()
    {
        var handler = new UnhandledExceptionHandler(NullLogger<UnhandledExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        context.Items[CorrelationId.ItemKey] = "trace-abc123";
        context.Request.Method = "GET";
        context.Request.Path = "/api/v2/packages";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("database password leaked"),
            CancellationToken.None);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Contains(UnhandledExceptionHandler.SafeMessage, body, StringComparison.Ordinal);
        Assert.Contains("trace-abc123", body, StringComparison.Ordinal);
        Assert.DoesNotContain("database password leaked", body, StringComparison.Ordinal);
    }

    [Fact]
    public void OpsAlertGate_WaitsForThresholdAndCooldown()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        Assert.False(OpsAlertGate.ShouldAlertHealth(2, 3, now, DateTime.MinValue, TimeSpan.FromMinutes(15)));
        Assert.True(OpsAlertGate.ShouldAlertHealth(3, 3, now, DateTime.MinValue, TimeSpan.FromMinutes(15)));
        Assert.False(OpsAlertGate.ShouldAlertErrorSpike(10, 10, now, now.AddMinutes(-5), TimeSpan.FromMinutes(15)));
        Assert.True(OpsAlertGate.ShouldAlertErrorSpike(10, 10, now, now.AddMinutes(-16), TimeSpan.FromMinutes(15)));
    }

    [Fact]
    public void Create_PrefersSafeCallerHeader()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationId.HeaderName] = "mobile-req-01";
        Activity.Current = null;

        Assert.Equal("mobile-req-01", CorrelationId.Create(context));
    }
}
