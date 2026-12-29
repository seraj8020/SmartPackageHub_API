using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartPackageHub.HubManagement.Infrastructure;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class ApiEndpointTests
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ApiEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Healthz_ReturnsSuccess()
    {
        var response = await _client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Host_UsesIsolatedDatabase()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var connection = db.Database.GetConnectionString() ?? string.Empty;

        Assert.Contains("sph_api_it", connection, StringComparison.Ordinal);
        Assert.DoesNotContain("PackageHubRevamp", connection, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("139.59.77.243", connection, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Liveness_ReturnsSuccess()
    {
        var response = await _client.GetAsync("/liveness");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ConsentNotice_ReturnsCurrentVersions()
    {
        var societies = await _client.GetAsync("/api/v2/societies");
        Assert.Equal(HttpStatusCode.OK, societies.StatusCode);

        var response = await _client.GetAsync("/api/v2/consent/notice");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        var root = document.RootElement;
        var notice = root.TryGetProperty("noticeVersion", out var camel)
            ? camel.GetString()
            : root.GetProperty("NoticeVersion").GetString();

        Assert.False(string.IsNullOrWhiteSpace(notice));
        Assert.False(string.IsNullOrWhiteSpace(response.Headers.GetValues(CorrelationHeader).Single()));
    }

    [Fact]
    public async Task UnhandledException_ReturnsSafeMessageAndCorrelationId()
    {
        var response = await _client.GetAsync("/__integration/throw");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var correlationId = response.Headers.GetValues(CorrelationHeader).Single();
        var body = await response.Content.ReadAsStringAsync();

        Assert.False(string.IsNullOrWhiteSpace(correlationId));
        Assert.Contains("Something went wrong. Please try again.", body, StringComparison.Ordinal);
        Assert.Contains(correlationId, body, StringComparison.Ordinal);
        Assert.DoesNotContain("integration boom", body, StringComparison.Ordinal);
    }

    private const string CorrelationHeader = "X-Correlation-Id";
}
