using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class CrossStaffDeliveryIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public CrossStaffDeliveryIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AnotherSocietyStaff_CanDispatchAndDeliver_AndTimelineShowsThatStaff()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var intakeStaff = await InviteStaffAsync(adminToken, societyId, "in-" + suffix, "91");
        var handoverStaff = await InviteStaffAsync(adminToken, societyId, "out-" + suffix, "92");
        var phone = "96" + Digits(suffix);
        var residentId = await AddResidentAsync(societyId, phone, suffix);
        await CreateShelfAsync(adminToken, societyId);

        var intakeToken = await LoginStaffAsync(intakeStaff.Username, intakeStaff.Password);
        var handoverToken = await LoginStaffAsync(handoverStaff.Username, handoverStaff.Password);
        var packageId = await ConfirmIntakeAsync(intakeToken, intakeStaff.UserId, societyId, residentId, suffix);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/shelf", intakeToken, new { shelfCode = "A-01-1", isColdStorage = false });

        await SendOkAsync(HttpMethod.Put, $"/api/v2/packages/{packageId}/dispatch", handoverToken, null);

        var otpBody = await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/pickup-otp", handoverToken, null);
        var otp = ReadString(otpBody, "pickupOtp");
        Assert.False(string.IsNullOrWhiteSpace(otp));

        using var deliver = Authorized(
            HttpMethod.Post,
            $"/api/v2/packages/{packageId}/deliver",
            handoverToken,
            new
            {
                token = otp,
                method = "CounterPickup",
                staffUserId = handoverStaff.UserId,
            });
        var deliverResponse = await _client.SendAsync(deliver);
        var deliverBody = await deliverResponse.Content.ReadAsStringAsync();
        Assert.True(deliverResponse.StatusCode == HttpStatusCode.OK, deliverBody);

        using var timelineRequest = Authorized(
            HttpMethod.Get,
            $"/api/v2/analytics/audit/packages/{packageId}/timeline?societyId={societyId}",
            adminToken,
            null);
        var timelineResponse = await _client.SendAsync(timelineRequest);
        var timelineText = await timelineResponse.Content.ReadAsStringAsync();
        Assert.True(timelineResponse.IsSuccessStatusCode, timelineText);
        var timeline = JsonSerializer.Deserialize<JsonElement>(timelineText, Json);
        var events = timeline.GetProperty("events");
        Assert.Contains(
            events.EnumerateArray(),
            item => KindIs(item, "out-for-door") && StaffIs(item, handoverStaff.Username));
        Assert.Contains(
            events.EnumerateArray(),
            item => KindIs(item, "delivered") && StaffIs(item, handoverStaff.Username));
        Assert.DoesNotContain(
            events.EnumerateArray(),
            item => (KindIs(item, "out-for-door") || KindIs(item, "delivered")) &&
                    StaffIs(item, intakeStaff.Username));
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
            name = "Cross Staff " + suffix,
            contactEmail = $"cross-{suffix}@example.test",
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
        string suffix,
        string phonePrefix)
    {
        var username = "staff-" + suffix;
        const string password = "Staff@123";
        using var request = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.test",
            phoneNumber = phonePrefix + Digits(suffix),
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
        return ReadGuid(JsonSerializer.Deserialize<JsonElement>(text, Json), "id");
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

    private async Task<Guid> ConfirmIntakeAsync(
        string staffToken,
        Guid staffUserId,
        Guid societyId,
        Guid residentId,
        string suffix)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/intake/confirm", staffToken, new
        {
            clientRequestId = "cross-" + suffix,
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
        return ReadGuid(body, "packageId");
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

    private async Task<JsonElement> SendOkAsync(HttpMethod method, string url, string token, object? body)
    {
        using var request = Authorized(method, url, token, body);
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} => {(int)response.StatusCode}: {text}");
        return string.IsNullOrWhiteSpace(text)
            ? default
            : JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token, object? body)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrWhiteSpace(text));
        return JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static Guid ReadGuid(JsonElement body, string name)
    {
        if (body.TryGetProperty(name, out var value) ||
            body.TryGetProperty(char.ToUpperInvariant(name[0]) + name[1..], out value))
        {
            return value.GetGuid();
        }

        throw new InvalidOperationException($"Missing {name}.");
    }

    private static string? ReadString(JsonElement body, string name)
    {
        if (body.TryGetProperty(name, out var value) ||
            body.TryGetProperty(char.ToUpperInvariant(name[0]) + name[1..], out value))
        {
            return value.GetString();
        }

        return null;
    }

    private static bool KindIs(JsonElement item, string kind) =>
        string.Equals(ReadString(item, "kind"), kind, StringComparison.OrdinalIgnoreCase);

    private static bool StaffIs(JsonElement item, string username) =>
        string.Equals(ReadString(item, "staffUsername"), username, StringComparison.OrdinalIgnoreCase);

    private static string Digits(string suffix) =>
        new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '7')[..8];
}
