using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class ShelfConcurrencyIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public ShelfConcurrencyIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ConcurrentShelves_DoNotOverfillOneSlotOrIssueTwoOtpsForOnePackage()
    {
        var setup = await SeedSocietyWithOneSlotAsync();

        var firstPackage = await ConfirmIntakeAsync(setup, "A");
        var secondPackage = await ConfirmIntakeAsync(setup, "B");

        var capacityRace = await Task.WhenAll(
            AssignShelfAsync(setup.StaffToken, firstPackage, "capacity-a"),
            AssignShelfAsync(setup.StaffToken, secondPackage, "capacity-b"));

        Assert.True(
            capacityRace.Count(result => result.Status == HttpStatusCode.OK) == 1 &&
            capacityRace.Count(result => result.Status == HttpStatusCode.Conflict) == 1,
            string.Join(" | ", capacityRace.Select(result => $"{(int)result.Status}:{result.Body}")));

        var winner = capacityRace.Single(result => result.Status == HttpStatusCode.OK);
        var samePackageRace = await Task.WhenAll(
            AssignShelfAsync(setup.StaffToken, winner.PackageId, "same-1"),
            AssignShelfAsync(setup.StaffToken, winner.PackageId, "same-2"));
        Assert.All(samePackageRace, result => Assert.Equal(HttpStatusCode.Conflict, result.Status));

        var fresh = await SeedSocietyWithOneSlotAsync();
        var packageId = await ConfirmIntakeAsync(fresh, "C");
        var original = await AssignShelfAsync(fresh.StaffToken, packageId, "retry-key");
        var retry = await AssignShelfAsync(fresh.StaffToken, packageId, "retry-key");
        Assert.True(original.Status == HttpStatusCode.OK, original.Body);
        Assert.True(retry.Status == HttpStatusCode.OK, retry.Body);
        Assert.Equal(original.PickupOtp, retry.PickupOtp);
        Assert.False(string.IsNullOrWhiteSpace(original.PickupOtp));
    }

    private async Task<Setup> SeedSocietyWithOneSlotAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phone = "96" + Digits(suffix);
        var residentId = await AddResidentAsync(societyId, phone, suffix);
        await CreateShelfAsync(adminToken, societyId);
        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);
        _ = phone;
        return new Setup(staffToken, staff.UserId, societyId, residentId, suffix);
    }

    private async Task<Guid> ConfirmIntakeAsync(Setup setup, string marker)
    {
        using var request = Authorized(HttpMethod.Post, "/api/v2/intake/confirm", setup.StaffToken, new
        {
            clientRequestId = "intake-" + setup.Suffix + marker,
            tower = "A",
            flatNumber = "101",
            recipientName = "Resident " + setup.Suffix,
            courier = "Delhivery",
            awb = "DL" + setup.Suffix.ToUpperInvariant() + marker,
            residentId = setup.ResidentId,
            societyId = setup.SocietyId,
            staffUserId = setup.StaffUserId,
            matchStatus = "MATCHED",
            category = "Parcel",
        });
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadGuid(body, "packageId");
    }

    private async Task<ShelfCall> AssignShelfAsync(
        string staffToken,
        Guid packageId,
        string idempotencyKey,
        string shelfCode = "A-01-1")
    {
        using var request = Authorized(
            HttpMethod.Post,
            $"/api/v2/packages/{packageId}/shelf",
            staffToken,
            new { shelfCode, isColdStorage = false });
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        string? otp = null;
        if (response.StatusCode == HttpStatusCode.OK)
        {
            var body = JsonSerializer.Deserialize<JsonElement>(text, Json);
            otp = ReadString(body, "pickupOtp");
        }

        return new ShelfCall(packageId, response.StatusCode, otp, text);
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
            name = "Shelf Race " + suffix,
            contactEmail = $"shelf-{suffix}@example.test",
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
        var username = "shelf-" + suffix;
        const string password = "Staff@123";
        using var request = Authorized(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.test",
            phoneNumber = "95" + Digits(suffix),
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

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = ReadString(body, "token");
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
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

    private static string Digits(string suffix) =>
        new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, '7')[..8];

    private sealed record Setup(
        string StaffToken,
        Guid StaffUserId,
        Guid SocietyId,
        Guid ResidentId,
        string Suffix);

    private sealed record ShelfCall(Guid PackageId, HttpStatusCode Status, string? PickupOtp, string Body);
}
