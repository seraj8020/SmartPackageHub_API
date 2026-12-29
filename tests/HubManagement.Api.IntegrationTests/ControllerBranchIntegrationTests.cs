using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class ControllerBranchIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public ControllerBranchIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AdminSurfaces_RejectAnonymousSessionsAndExerciseErrorMaps()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/couriers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/v2/intake/confirm", new { courier = "Delhivery" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/api/v2/societies/{Guid.NewGuid()}/packages")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/v2/packages", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/v2/societies")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/admin/faqs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/admin/support/sla-targets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/admin/support/requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/api/v2/societies/{Guid.NewGuid()}/delivery-slot-windows")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/analytics/dashboard/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v2/analytics/audit/packages/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PutAsJsonAsync($"/api/v2/users/{Guid.NewGuid()}", new { email = "a@example.com" })).StatusCode);

        var badStaff = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username = "", password = "" });
        Assert.Equal(HttpStatusCode.Unauthorized, badStaff.StatusCode);
        var unknownStaff = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username = "nobody.here", password = "Staff@123" });
        Assert.Equal(HttpStatusCode.Unauthorized, unknownStaff.StatusCode);
        var badPlatform = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new { username = "platform.admin", password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, badPlatform.StatusCode);
        var missingMfa = await _client.PostAsJsonAsync("/api/v2/auth/platform/mfa/verify", new { mfaToken = "", code = "" });
        Assert.False(missingMfa.IsSuccessStatusCode);
        var expiredMfa = await _client.PostAsJsonAsync("/api/v2/auth/platform/mfa/verify", new { mfaToken = "expired-token", code = "123456" });
        Assert.False(expiredMfa.IsSuccessStatusCode);

        var adminToken = await LoginPlatformAdminAsync();
        using var export = Authorized(HttpMethod.Get, "/api/v2/analytics/audit/packages/export", adminToken);
        var exportResponse = await _client.SendAsync(export);
        Assert.Equal(HttpStatusCode.BadRequest, exportResponse.StatusCode);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);

        using var staffFaq = Authorized(HttpMethod.Get, "/api/v2/admin/faqs", staffToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(staffFaq)).StatusCode);

        using var missingCourier = Authorized(HttpMethod.Put, $"/api/v2/couriers/{Guid.NewGuid()}", adminToken);
        missingCourier.Content = JsonContent.Create(new { carrierName = "Delhivery", agentName = "Agent", phone = "9876500001" });
        var missingCourierResponse = await _client.SendAsync(missingCourier);
        Assert.Equal(HttpStatusCode.NotFound, missingCourierResponse.StatusCode);

        using var missingBlacklist = Authorized(HttpMethod.Post, $"/api/v2/couriers/{Guid.NewGuid()}/blacklist", adminToken);
        missingBlacklist.Content = JsonContent.Create(new { reason = "Repeated no-show" });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingBlacklist)).StatusCode);

        using var missingLift = Authorized(HttpMethod.Post, $"/api/v2/couriers/blacklist/{Guid.NewGuid()}/lift", adminToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingLift)).StatusCode);

        using var missingFaq = Authorized(HttpMethod.Put, $"/api/v2/admin/faqs/{Guid.NewGuid()}", adminToken);
        missingFaq.Content = JsonContent.Create(new { category = "Pickup", question = "How do I collect?", answer = "Show the OTP.", sortOrder = 1, isPublished = true });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingFaq)).StatusCode);

        using var missingUser = Authorized(HttpMethod.Put, $"/api/v2/users/{Guid.NewGuid()}", adminToken);
        missingUser.Content = JsonContent.Create(new { email = "missing@example.com", societyId });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingUser)).StatusCode);

        using var badInvite = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken);
        badInvite.Content = JsonContent.Create(new { username = "x", email = "bad", phoneNumber = "12", role = "Courier", password = "1", societyId });
        var badInviteResponse = await _client.SendAsync(badInvite);
        Assert.Equal(HttpStatusCode.BadRequest, badInviteResponse.StatusCode);

        using var import = Authorized(HttpMethod.Post, "/api/v2/users/residents/import", adminToken);
        import.Content = new MultipartFormDataContent();
        var importResponse = await _client.SendAsync(import);
        Assert.Equal(HttpStatusCode.BadRequest, importResponse.StatusCode);

        using var missingTicket = Authorized(HttpMethod.Post, $"/api/v2/admin/support/requests/{Guid.NewGuid()}/first-response", adminToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingTicket)).StatusCode);

        using var missingWindowSociety = Authorized(HttpMethod.Get, $"/api/v2/societies/{Guid.NewGuid()}/delivery-slot-windows", adminToken);
        var windowResponse = await _client.SendAsync(missingWindowSociety);
        Assert.True(
            windowResponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.OK or HttpStatusCode.BadRequest,
            await windowResponse.Content.ReadAsStringAsync());

        using var offboard = Authorized(HttpMethod.Get, $"/api/v2/admin/societies/{societyId}/offboard", adminToken);
        var offboardResponse = await _client.SendAsync(offboard);
        Assert.True(offboardResponse.IsSuccessStatusCode, await offboardResponse.Content.ReadAsStringAsync());

        using var cod = Authorized(HttpMethod.Post, $"/api/v2/packages/{Guid.NewGuid()}/cod/approve", staffToken);
        var codResponse = await _client.SendAsync(cod);
        Assert.Equal(HttpStatusCode.Forbidden, codResponse.StatusCode);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new { username = "platform.admin", password = "Staff@123" });
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonSerializer.Deserialize<JsonElement>(text, Json);
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/societies", adminToken);
        request.Content = JsonContent.Create(new
        {
            name = "Branch Society " + suffix,
            contactEmail = $"branch-{suffix}@example.com",
            phone = "9800000007",
            address = new { street = "7 Test Street", city = "Bengaluru", state = "KA", zipCode = "560001", country = "IN" },
        });
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("id").GetGuid();
    }

    private async Task<(string Username, string Password)> InviteStaffAsync(string adminToken, Guid societyId, string suffix)
    {
        var username = "branch-staff-" + suffix;
        using var request = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken);
        request.Content = JsonContent.Create(new
        {
            username,
            email = $"{username}@example.com",
            phoneNumber = "87" + new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '2')[..8],
            role = "Staff",
            password = "Staff@123",
            societyId,
        });
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return (username, "Staff@123");
    }

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonSerializer.Deserialize<JsonElement>(text, Json).GetProperty("token").GetString()!;
    }
}
