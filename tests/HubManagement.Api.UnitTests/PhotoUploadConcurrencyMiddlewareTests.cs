using Microsoft.AspNetCore.Http;
using SmartPackageHub.HubManagement.Api;
using SmartPackageHub.HubManagement.Api.Middleware;

namespace HubManagement.Api.UnitTests;

public sealed class PhotoUploadConcurrencyMiddlewareTests
{
    [Theory]
    [InlineData("POST", "/api/v2/intake/photos", true)]
    [InlineData("POST", "/api/v2/intake/photos/base64", true)]
    [InlineData("POST", "/api/v2/intake/11111111-1111-1111-1111-111111111111/damage", true)]
    [InlineData("POST", "/api/v2/intake/photos/link", false)]
    [InlineData("POST", "/api/v2/intake/confirm", false)]
    [InlineData("GET", "/api/v2/intake/photos/base64", false)]
    public void IsPhotoUpload_MatchesArrivalAndDamageUploads(string method, string path, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;

        Assert.Equal(expected, PhotoUploadConcurrencyMiddleware.IsPhotoUpload(context.Request));
    }

    [Fact]
    public async Task InvokeAsync_PassesThroughNonPhotoRequests()
    {
        using var gate = new PhotoUploadConcurrencyGate(1, TimeSpan.FromSeconds(1));
        var nextCalled = false;
        var middleware = new PhotoUploadConcurrencyMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            gate);
        var context = CreateContext("POST", "/api/v2/intake/confirm");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_QueuesUntilASlotIsFree()
    {
        using var gate = new PhotoUploadConcurrencyGate(1, TimeSpan.FromSeconds(2));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = new PhotoUploadConcurrencyMiddleware(
            async _ =>
            {
                entered.SetResult();
                await release.Task.ConfigureAwait(false);
            },
            gate);
        var secondNext = false;
        var second = new PhotoUploadConcurrencyMiddleware(
            _ =>
            {
                secondNext = true;
                return Task.CompletedTask;
            },
            gate);

        var firstCall = first.InvokeAsync(CreateContext("POST", "/api/v2/intake/photos/base64"));
        await entered.Task;
        var secondCall = second.InvokeAsync(CreateContext("POST", "/api/v2/intake/photos/base64"));
        await Task.Delay(50);
        Assert.False(secondNext);

        release.SetResult();
        await firstCall;
        await secondCall;
        Assert.True(secondNext);
    }

    [Fact]
    public async Task InvokeAsync_Returns503WhenTheQueueTimesOut()
    {
        using var gate = new PhotoUploadConcurrencyGate(1, TimeSpan.FromMilliseconds(40));
        Assert.True(await gate.TryEnterAsync(CancellationToken.None));

        var nextCalled = false;
        var middleware = new PhotoUploadConcurrencyMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            gate);
        var context = CreateContext("POST", "/api/v2/intake/photos/base64");

        await middleware.InvokeAsync(context);
        gate.Exit();

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    private static DefaultHttpContext CreateContext(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }
}
