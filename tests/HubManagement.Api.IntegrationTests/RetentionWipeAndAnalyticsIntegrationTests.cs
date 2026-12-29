using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HubManagement.Application.Retention.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartPackageHub.HubManagement.Infrastructure;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class RetentionWipeAndAnalyticsIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public RetentionWipeAndAnalyticsIntegrationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task IsolatedSociety_CoversAnalyticsFiltersRetentionPurgeAndWipeAfterCoolOff()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyName = "Retention Wipe " + suffix;
        var societyId = await CreateSocietyAsync(adminToken, societyName, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phone = "97" + Digits(suffix, '7');
        var residentId = await AddResidentAsync(societyId, phone, suffix);
        await CreateShelfAsync(adminToken, societyId);
        var staffToken = await LoginStaffAsync(staff.Username);
        var packageId = await ConfirmAndDeliverAsync(staff.UserId, staffToken, societyId, residentId, suffix);

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await SendOkAsync(HttpMethod.Post, "/api/v2/analytics/rollup", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/metric-packages?societyId={societyId}&metric=received&day={today}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/metric-packages?societyId={societyId}&metric=delivered&day={today}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/metric-packages?societyId={societyId}&metric=pending&day={today}&page=1&pageSize=5", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/recent-activity?societyId={societyId}&day={today}&take=20", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/weekly-trend?societyId={societyId}&days=14", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/courier-split?societyId={societyId}&days=30", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/top-scanners?societyId={societyId}&days=7&take=3", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/audit/packages?societyId={societyId}&q=DL{suffix.ToUpperInvariant()}&courier=Delhivery&fromDate={today}&toDate={today}&page=1&pageSize=10", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/audit/events?societyId={societyId}&q=Intake&fromDate={today}&toDate={today}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/reports/summary?societyId={societyId}&days=30", adminToken, null);

        await BackdateDeliveryAsync(packageId);
        using (var scope = _factory.Services.CreateScope())
        {
            var retention = scope.ServiceProvider.GetRequiredService<DeliveredPackageRetentionService>();
            var summary = await retention.RunAsync(CancellationToken.None);
            Assert.True(summary.CandidatesFound >= 1);
            Assert.True(summary.AnonymisedCount + summary.HardDeletedCount >= 1);

            var otpPurge = scope.ServiceProvider.GetRequiredService<OtpRetentionPurgeService>();
            var otpSummary = await otpPurge.RunAsync(CancellationToken.None);
            Assert.True(otpSummary.DeletedCount >= 0);
        }

        var wipeSocietyName = "Isolated Wipe " + suffix;
        var wipeSocietyId = await CreateSocietyAsync(adminToken, wipeSocietyName, suffix + "w");
        await AddResidentAsync(wipeSocietyId, "98" + Digits(suffix, '8'), suffix + "w");
        var export = await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/societies/{wipeSocietyId}/offboard/export", adminToken, new { confirmed = true, societyId = wipeSocietyId });
        await RedeemDownloadAsync(adminToken, export);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/societies/{wipeSocietyId}/offboard/cool-off", adminToken, new
        {
            confirmSocietyName = wipeSocietyName,
            coolOffDays = 30,
        });

        using (var early = new HttpRequestMessage(HttpMethod.Post, $"/api/v2/admin/societies/{wipeSocietyId}/offboard/wipe"))
        {
            early.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            early.Content = JsonContent.Create(new { confirmSocietyName = wipeSocietyName });
            var earlyResponse = await _client.SendAsync(early);
            Assert.Equal(HttpStatusCode.BadRequest, earlyResponse.StatusCode);
        }

        await BackdateCoolOffAsync(wipeSocietyId);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/societies/{wipeSocietyId}/offboard/wipe", adminToken, new { confirmSocietyName = wipeSocietyName });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/societies/{wipeSocietyId}/offboard", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/societies/{wipeSocietyId}/offboard/audit", adminToken, null);
    }

    private async Task BackdateDeliveryAsync(Guid packageId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var delivery = await db.Deliveries.SingleAsync(d => d.PackageId == packageId);
        db.Entry(delivery).Property(d => d.DeliveredAt).CurrentValue = DateTime.UtcNow.AddMonths(-25);
        var package = await db.Packages.SingleAsync(p => p.Id == packageId);
        db.Entry(package).Property(p => p.RecievedAt).CurrentValue = DateTime.UtcNow.AddMonths(-25);
        db.Entry(package).Property(p => p.Status).CurrentValue = PackageStatus.Delivered;
        await db.SaveChangesAsync();
    }

    private async Task BackdateCoolOffAsync(Guid societyId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var society = await db.Societies.SingleAsync(s => s.Id == societyId);
        db.Entry(society).Property(s => s.CoolOffEndsAtUtc).CurrentValue = DateTime.UtcNow.AddMinutes(-5);
        await db.SaveChangesAsync();
    }

    private async Task<Guid> ConfirmAndDeliverAsync(Guid staffUserId, string staffToken, Guid societyId, Guid residentId, string suffix)
    {
        var confirm = await SendOkAsync(HttpMethod.Post, "/api/v2/intake/confirm", staffToken, new
        {
            clientRequestId = "ret-" + suffix,
            tower = "A",
            flatNumber = "101",
            recipientName = "Resident " + suffix,
            courier = "Delhivery",
            awb = "DL" + suffix.ToUpperInvariant(),
            residentId,
            societyId,
            staffUserId,
            matchStatus = "MATCHED",
            category = "Parcel",
        });
        var packageId = ReadGuid(confirm, "packageId");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/shelf", staffToken, new { shelfCode = "A-01-1", isColdStorage = false });
        await SendOkAsync(HttpMethod.Put, $"/api/v2/packages/{packageId}/dispatch", staffToken, null);
        var otpBody = await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/pickup-otp", staffToken, null);
        var otp = ReadString(otpBody, "pickupOtp");
        Assert.False(string.IsNullOrWhiteSpace(otp));
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/deliver", staffToken, new { token = otp, method = "CounterPickup" });
        return packageId;
    }

    private async Task RedeemDownloadAsync(string adminToken, JsonElement export)
    {
        var path = ReadString(export, "downloadPath");
        Assert.False(string.IsNullOrWhiteSpace(path));
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var response = await _client.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new { username = "platform.admin", password = "Staff@123" });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "accessToken")!;
    }

    private async Task<string> LoginStaffAsync(string username)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password = "Staff@123" });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "token")!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string name, string suffix)
    {
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/societies", adminToken, new
        {
            name,
            contactEmail = $"retention-{suffix}@example.com",
            phone = "9800000007",
            address = new { street = "7 Test Street", city = "Bengaluru", state = "KA", zipCode = "560001", country = "IN" },
        });
        return ReadGuid(body, "id");
    }

    private async Task<(string Username, Guid UserId)> InviteStaffAsync(string adminToken, Guid societyId, string suffix)
    {
        var username = "retention-" + suffix;
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.com",
            phoneNumber = "89" + Digits(suffix, '2'),
            role = "Staff",
            password = "Staff@123",
            societyId,
        });
        return (username, ReadGuid(body, "id"));
    }

    private async Task<Guid> AddResidentAsync(Guid societyId, string phone, string suffix)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/residents/addresident", new
        {
            societyId,
            userId = Guid.Empty,
            fullname = "Retention Resident " + suffix,
            phoneNo = phone,
            towerWing = "A",
            flatnumber = "101",
            isMember = true,
            isActive = true,
            consent = new { coreService = true, marketing = false, analytics = false, noticeVersion = "2026-12-18b", policyVersion = "2026-12-18b", channel = "Web" },
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return ReadGuid(JsonSerializer.Deserialize<JsonElement>(text, Json), "id");
    }

    private async Task CreateShelfAsync(string adminToken, Guid societyId)
    {
        await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/shelves", adminToken, new
        {
            code = "A-01-1",
            towerOrWing = "A",
            isColdStorage = false,
            capacity = 10,
            isReturnShelf = false,
            zone = "A",
            aisle = "01",
            tier = 1,
        });
    }

    private async Task<JsonElement> SendOkAsync(HttpMethod method, string url, string? token, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{method} {url} => {(int)response.StatusCode}: {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static Guid ReadGuid(JsonElement body, string name)
    {
        if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.TryGetGuid(out var id))
            return id;
        throw new InvalidOperationException($"Missing {name} in {body}");
    }

    private static string? ReadString(JsonElement body, string name)
    {
        if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            return value.GetString();
        return null;
    }

    private static string Digits(string suffix, char fill)
    {
        var digits = new string(suffix.Where(char.IsDigit).ToArray());
        if (digits.Length >= 8)
            return digits[..8];
        return digits.PadRight(8, fill);
    }
}
