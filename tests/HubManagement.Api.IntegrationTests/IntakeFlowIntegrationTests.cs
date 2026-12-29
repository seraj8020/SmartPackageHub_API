using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class IntakeFlowIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public IntakeFlowIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task IntakeFlow_RegistersSocietyStaffAndResident_ThenDeliversPackage()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();

        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phoneDigits = new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '1')[..8];
        var residentPhone = "98" + phoneDigits;
        var residentId = await AddResidentAsync(societyId, residentPhone, suffix);
        await CreateShelfAsync(adminToken, societyId);

        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);
        await AssertIntakeLookupsAsync(staffToken, societyId, residentPhone);

        var packageId = await ConfirmIntakeAsync(staffToken, staff.UserId, societyId, residentId, residentPhone, suffix);
        await AssignShelfAsync(staffToken, packageId);
        await DispatchAsync(staffToken, packageId);
        var pickupOtp = await GeneratePickupOtpAsync(staffToken, packageId);
        await DeliverAsync(staffToken, packageId, pickupOtp);

        var residentToken = await LoginResidentAsync(residentPhone);
        await AcceptConsentAsync(residentToken, residentId);
        await AssertResidentSeesDeliveredPackageAsync(residentToken, residentId, packageId);
        await AssertAdminCanReadIntakeRecordsAsync(adminToken, societyId, packageId);
        await AssertResidentCanReadProfileAsync(residentToken, residentId);
    }

    [Fact]
    public async Task IntakeConfirm_RejectsAnonymousCaller()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/intake/confirm", new
        {
            courier = "Delhivery",
            recipientName = "No Tracking",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task IntakeConfirm_RejectsMissingTrackingNumber()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);

        using var request = Authorized(HttpMethod.Post, "/api/v2/intake/confirm", staffToken, new
        {
            courier = "Delhivery",
            recipientName = "No Tracking",
        });
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Tracking number", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StaffLogin_RejectsWrongPassword()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new
        {
            username = "platform.admin",
            password = "wrong-password",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new
        {
            username = "platform.admin",
            password = "Staff@123",
        });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = ReadString(body, "accessToken");
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/societies", adminToken, new
        {
            name = "Intake Flow " + suffix,
            contactEmail = $"society-{suffix}@example.test",
            phone = "9800000001",
            address = new
            {
                street = "1 Test Street",
                city = "Bengaluru",
                state = "KA",
                zipCode = "560001",
                country = "IN",
            },
        });
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadGuid(body, "id");
    }

    private async Task<(string Username, string Password, Guid UserId)> InviteStaffAsync(
        string adminToken,
        Guid societyId,
        string suffix)
    {
        var username = "staff-" + suffix;
        const string password = "Staff@123";
        using var request = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.test",
            phoneNumber = "97" + new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '2')[..8],
            role = "Staff",
            password,
            societyId,
        });
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (username, password, ReadGuid(body, "id"));
    }

    private async Task<Guid> AddResidentAsync(Guid societyId, string phone, string suffix)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/residents/addresident", new
        {
            societyId,
            userId = Guid.Empty,
            fullname = "Resident " + suffix,
            phoneNo = phone,
            towerWing = "A",
            flatnumber = "101",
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
        Assert.True(response.StatusCode == HttpStatusCode.OK, text);
        var body = JsonSerializer.Deserialize<JsonElement>(text, Json);
        return ReadGuid(body, "id");
    }

    private async Task CreateShelfAsync(string adminToken, Guid societyId)
    {
        using var request = Authorized(HttpMethod.Post, $"/api/v2/societies/{societyId}/shelves", adminToken, new
        {
            code = "A-01-1",
            towerOrWing = "A",
            isColdStorage = false,
            capacity = 1,
            zone = "A",
            aisle = "01",
            tier = 1,
        });
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = ReadString(body, "token");
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
    }

    private async Task AssertIntakeLookupsAsync(string staffToken, Guid societyId, string phone)
    {
        using var parseRequest = Authorized(HttpMethod.Post, "/api/v2/intake/parse", staffToken, new
        {
            text = "Delhivery AWB DL1234567890 Tower A Flat 101 Deliver to Resident",
        });
        var parse = await _client.SendAsync(parseRequest);
        Assert.Equal(HttpStatusCode.OK, parse.StatusCode);

        using var matchRequest = Authorized(HttpMethod.Get, $"/api/v2/intake/match?tower=A&flat=101&societyId={societyId}", staffToken, null);
        var match = await _client.SendAsync(matchRequest);
        Assert.Equal(HttpStatusCode.OK, match.StatusCode);

        using var searchRequest = Authorized(HttpMethod.Get, $"/api/v2/intake/residents?q={phone}&societyId={societyId}", staffToken, null);
        var search = await _client.SendAsync(searchRequest);
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);

        using var shelfRequest = Authorized(HttpMethod.Get, $"/api/v2/intake/shelf?societyId={societyId}&towerOrWing=A", staffToken, null);
        var shelf = await _client.SendAsync(shelfRequest);
        Assert.Equal(HttpStatusCode.OK, shelf.StatusCode);

        using var carriersRequest = Authorized(HttpMethod.Get, $"/api/v2/intake/carriers?societyId={societyId}", staffToken, null);
        var carriers = await _client.SendAsync(carriersRequest);
        Assert.Equal(HttpStatusCode.OK, carriers.StatusCode);
    }

    private async Task<Guid> ConfirmIntakeAsync(
        string staffToken,
        Guid staffUserId,
        Guid societyId,
        Guid residentId,
        string phone,
        string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/intake/confirm", staffToken, new
        {
            clientRequestId = "intake-" + suffix,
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
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Received", ReadString(body, "status"));
        _ = phone;
        return ReadGuid(body, "packageId");
    }

    private async Task AssignShelfAsync(string staffToken, Guid packageId)
    {
        using var request = Authorized(
            HttpMethod.Post,
            $"/api/v2/packages/{packageId}/shelf",
            staffToken,
            new { shelfCode = "A-01-1", isColdStorage = false });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
    }

    private async Task DispatchAsync(string staffToken, Guid packageId)
    {
        using var request = Authorized(HttpMethod.Put, $"/api/v2/packages/{packageId}/dispatch", staffToken, null);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
    }

    private async Task<string> GeneratePickupOtpAsync(string staffToken, Guid packageId)
    {
        using var request = Authorized(HttpMethod.Post, $"/api/v2/packages/{packageId}/pickup-otp", staffToken, null);
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var otp = ReadString(body, "pickupOtp");
        Assert.False(string.IsNullOrWhiteSpace(otp));
        return otp!;
    }

    private async Task DeliverAsync(string staffToken, Guid packageId, string otp)
    {
        using var request = Authorized(HttpMethod.Post, $"/api/v2/packages/{packageId}/deliver", staffToken, new
        {
            token = otp,
            method = "CounterPickup",
        });
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
    }

    private async Task<string> LoginResidentAsync(string phone)
    {
        var otpResponse = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/request", new { phoneNumber = phone });
        var otpBody = await ReadAsync(otpResponse);
        Assert.Equal(HttpStatusCode.OK, otpResponse.StatusCode);
        var otp = ReadString(otpBody, "otp") ?? "123456";

        var verify = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/verify", new
        {
            phoneNumber = phone,
            otp,
        });
        var verifyBody = await ReadAsync(verify);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var token = ReadString(verifyBody, "token");
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
    }

    private async Task AcceptConsentAsync(string residentToken, Guid residentId)
    {
        using var request = Authorized(HttpMethod.Post, $"/api/v2/residents/{residentId}/consent", residentToken, new
        {
            coreService = true,
            marketing = false,
            analytics = false,
            noticeVersion = "2026-12-18b",
            policyVersion = "2026-12-18b",
            channel = "Mobile",
        });
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task AssertResidentSeesDeliveredPackageAsync(string residentToken, Guid residentId, Guid packageId)
    {
        using var request = Authorized(HttpMethod.Get, $"/api/v2/residents/{residentId}/packages/{packageId}", residentToken, null);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        Assert.Contains(packageId.ToString(), body, StringComparison.OrdinalIgnoreCase);
    }

    private async Task AssertAdminCanReadIntakeRecordsAsync(string adminToken, Guid societyId, Guid packageId)
    {
        string[] urls =
        [
            "/api/v2/societies",
            $"/api/v2/societies/{societyId}",
            $"/api/v2/societies/{societyId}/shelves",
            "/api/v2/users",
            $"/api/v2/analytics/dashboard/summary?societyId={societyId}",
            $"/api/v2/analytics/dashboard/weekly-trend?societyId={societyId}",
            $"/api/v2/analytics/dashboard/courier-split?societyId={societyId}",
            $"/api/v2/analytics/dashboard/top-scanners?societyId={societyId}",
            $"/api/v2/analytics/dashboard/recent-activity?societyId={societyId}",
            $"/api/v2/analytics/audit/packages?societyId={societyId}",
            $"/api/v2/analytics/audit/packages/{packageId}/timeline",
            $"/api/v2/analytics/reports/summary?societyId={societyId}",
        ];

        foreach (var url in urls)
        {
            using var request = Authorized(HttpMethod.Get, url, adminToken, null);
            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{url} => {(int)response.StatusCode}: {body}");
        }
    }

    private async Task AssertResidentCanReadProfileAsync(string residentToken, Guid residentId)
    {
        string[] urls =
        [
            $"/api/v2/residents/{residentId}/profile",
            $"/api/v2/residents/{residentId}/consent-status",
            $"/api/v2/residents/{residentId}/packages",
            $"/api/v2/residents/{residentId}/history",
            $"/api/v2/residents/{residentId}/overdue-reminders",
            $"/api/v2/residents/{residentId}/data-rights-requests",
            "/api/v2/auth/resident/session",
            "/api/v2/support/config",
            "/api/v2/support/faqs",
            $"/api/v2/support/requests?residentId={residentId}",
            "/api/v2/support/sla-targets",
            "/api/v2/consent/notice",
        ];

        foreach (var url in urls)
        {
            using var request = Authorized(HttpMethod.Get, url, residentToken, null);
            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{url} => {(int)response.StatusCode}: {body}");
        }
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token, object? body)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            Assert.Fail($"Expected JSON from {response.RequestMessage?.RequestUri}. Status {(int)response.StatusCode}.");
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text, Json);
        }
        catch (JsonException)
        {
            Assert.Fail($"Non-JSON response {(int)response.StatusCode}: {text}");
            throw;
        }
    }

    private static string? ReadString(JsonElement body, string name)
    {
        if (body.TryGetProperty(name, out var value))
        {
            return value.GetString();
        }

        var pascal = char.ToUpperInvariant(name[0]) + name[1..];
        return body.TryGetProperty(pascal, out var alt) ? alt.GetString() : null;
    }

    private static Guid ReadGuid(JsonElement body, string name)
    {
        var text = ReadString(body, name);
        Assert.True(Guid.TryParse(text, out var id), $"Missing guid '{name}'.");
        return id;
    }
}