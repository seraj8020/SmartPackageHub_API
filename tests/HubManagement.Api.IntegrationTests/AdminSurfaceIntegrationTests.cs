using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class AdminSurfaceIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public AdminSurfaceIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AdminSurface_CoversSocietyStaffCourierSupportAndAnalyticsReads()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phoneDigits = new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '3')[..8];
        var residentPhone = "96" + phoneDigits;
        var residentId = await AddResidentAsync(societyId, residentPhone, suffix);
        await CreateShelfAsync(adminToken, societyId);
        await CreateFaqAsync(adminToken, suffix);
        await CreateCourierAsync(adminToken, societyId, suffix);
        var residentToken = await LoginResidentAsync(residentPhone);
        await CreateSupportTicketAsync(residentToken, residentId, societyId, residentPhone, suffix);

        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);
        await AssertGetAsync("/api/v2/auth/staff/session", staffToken);
        await AssertGetAsync("/api/v2/auth/platform/session", adminToken);
        await AssertGetAsync($"/api/v2/societies/{societyId}/returns", staffToken);

        string[] adminUrls =
        [
            "/api/v2/features",
            "/api/v2/features/SmsOtp",
            "/api/v2/consent/notice",
            "/api/v2/support/faqs",
            "/api/v2/admin/faqs",
            $"/api/v2/admin/support/requests?societyId={societyId}",
            "/api/v2/admin/support/sla-targets",
            $"/api/v2/couriers?societyId={societyId}",
            $"/api/v2/couriers/carriers?societyId={societyId}",
            $"/api/v2/couriers/blacklist?societyId={societyId}",
            $"/api/v2/societies/{societyId}/packages",
            $"/api/v2/societies/{societyId}/shelf-inventory",
            $"/api/v2/societies/{societyId}/dispatchedpackages",
            $"/api/v2/societies/{societyId}/deliveredpackages",
            $"/api/v2/societies/{societyId}/delivery-slot-windows",
            $"/api/v2/delivery-slots/availability?societyId={societyId}",
            $"/api/v2/users/{staff.UserId}",
            "/api/v2/users/availability?field=username&value=missing-user",
            $"/api/v2/admin/societies/{societyId}/offboard",
            $"/api/v2/admin/societies/{societyId}/offboard/audit",
            $"/api/v2/admin/societies/{societyId}/data-rights-requests",
            "/api/v2/admin/data-rights-requests/overdue",
            $"/api/v2/admin/societies/{societyId}/erasure-requests",
            $"/api/v2/analytics/dashboard/metric-packages?societyId={societyId}&metric=pending",
            $"/api/v2/analytics/audit/events?societyId={societyId}",
            $"/api/v2/analytics/reports/daily?societyId={societyId}",
            $"/api/v2/analytics/reports/society-performance?societyId={societyId}",
            "/api/v2/scans/parse?vendor=Delhivery&code=DL12345678",
        ];

        foreach (var url in adminUrls)
        {
            await AssertGetAsync(url, adminToken);
        }

        using var export = Authorized(HttpMethod.Get, $"/api/v2/analytics/reports/export?societyId={societyId}", adminToken);
        var exportResponse = await _client.SendAsync(export);
        var exportBody = await exportResponse.Content.ReadAsStringAsync();
        Assert.True(exportResponse.IsSuccessStatusCode, exportBody);
        Assert.False(string.IsNullOrWhiteSpace(exportBody));
    }

    private async Task AssertGetAsync(string url, string token)
    {
        using var request = Authorized(HttpMethod.Get, url, token);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} => {(int)response.StatusCode}: {body}");
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new
        {
            username = "platform.admin",
            password = "Staff@123",
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonSerializer.Deserialize<JsonElement>(text, Json);
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/societies", adminToken, new
        {
            name = "Admin Surface " + suffix,
            contactEmail = $"surface-{suffix}@example.test",
            phone = "9800000003",
            address = new
            {
                street = "3 Test Street",
                city = "Bengaluru",
                state = "KA",
                zipCode = "560001",
                country = "IN",
            },
        });
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("id").GetGuid();
    }

    private async Task<(string Username, string Password, Guid UserId)> InviteStaffAsync(
        string adminToken,
        Guid societyId,
        string suffix)
    {
        var username = "surface-" + suffix;
        const string password = "Staff@123";
        using var request = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.test",
            phoneNumber = "95" + new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '4')[..8],
            role = "Staff",
            password,
            societyId,
        });
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("id").GetGuid();
        return (username, password, id);
    }

    private async Task<Guid> AddResidentAsync(Guid societyId, string phone, string suffix)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/residents/addresident", new
        {
            societyId,
            userId = Guid.Empty,
            fullname = "Surface Resident " + suffix,
            phoneNo = phone,
            towerWing = "B",
            flatnumber = "202",
            isMember = true,
            isActive = true,
            consent = new
            {
                coreService = true,
                marketing = false,
                analytics = false,
                noticeVersion = "2026-12-18b",
                policyVersion = "2026-12-18b",
                channel = "Web",
            },
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("id").GetGuid();
    }

    private async Task CreateShelfAsync(string adminToken, Guid societyId)
    {
        using var request = Authorized(HttpMethod.Post, $"/api/v2/societies/{societyId}/shelves", adminToken, new
        {
            code = "B-01-1",
            towerOrWing = "B",
            isColdStorage = false,
            capacity = 1,
            zone = "B",
            aisle = "01",
            tier = 1,
        });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
    }

    private async Task CreateFaqAsync(string adminToken, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/admin/faqs", adminToken, new
        {
            category = "Pickup",
            question = "How do I collect parcel " + suffix + "?",
            answer = "Show the pickup OTP at the hub desk.",
            sortOrder = 1,
            isPublished = true,
        });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
    }

    private async Task CreateCourierAsync(string adminToken, Guid societyId, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/couriers", adminToken, new
        {
            societyId,
            carrierName = "Delhivery",
            agentName = "Agent " + suffix,
            phone = "94" + new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '5')[..8],
            vehicleNumber = "KA01AB1234",
            employeeOrBadgeNumber = "B-" + suffix,
        });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, body);
    }

    private async Task<string> LoginResidentAsync(string phone)
    {
        var otpResponse = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/request", new { phoneNumber = phone });
        var otpText = await otpResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, otpResponse.StatusCode);
        var otpBody = JsonSerializer.Deserialize<JsonElement>(otpText, Json);
        var otp = otpBody.TryGetProperty("otp", out var otpValue) ? otpValue.GetString() : "123456";
        var verify = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/verify", new { phoneNumber = phone, otp });
        var verifyText = await verify.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var token = JsonSerializer.Deserialize<JsonElement>(verifyText, Json).GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
    }

    private async Task CreateSupportTicketAsync(string residentToken, Guid residentId, Guid societyId, string phone, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/support/requests", residentToken, new
        {
            residentId,
            societyId,
            subject = "Parcel question " + suffix,
            category = "Delivery",
            urgency = "Normal",
            message = "When will my parcel be ready for pickup?",
            residentPhone = phone,
            towerWing = "B",
            flatNumber = "202",
        });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
    }

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("token").GetString()!;
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }
}
