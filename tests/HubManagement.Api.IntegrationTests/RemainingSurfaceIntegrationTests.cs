using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class RemainingSurfaceIntegrationTests
{
    private const string TinyJpeg =
        "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAP//////////////////////////////////////////////////////////////////////////////////////wgALCAABAAEBAREA/8QAFAABAAAAAAAAAAAAAAAAAAAACf/aAAgBAQABPxA=";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public RemainingSurfaceIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task RemainingSurface_CoversPhotosSlotsErasureAnalyticsAndResidentReads()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phone = "94" + Digits(suffix, '4');
        var residentId = await AddResidentAsync(societyId, phone, suffix);
        var shelf = await CreateShelfAsync(adminToken, societyId, "C-01-1");
        await SendOkAsync(HttpMethod.Put, $"/api/v2/societies/{societyId}/shelves/{shelf}", adminToken, new
        {
            code = "C-01-1",
            towerOrWing = "C",
            isColdStorage = false,
            isReturnShelf = false,
            capacity = 3,
            zone = "C",
            aisle = "01",
            tier = 1,
        });

        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);
        await SendOkAsync(HttpMethod.Post, "/api/v2/intake/parse", staffToken, new { text = "Delhivery AWB DL" + suffix.ToUpperInvariant() + " Tower C Flat 303" });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/intake/match?tower=C&flat=303&name=Surface&societyId={societyId}", staffToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/intake/residents?q=Surface&societyId={societyId}", staffToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/intake/shelf?societyId={societyId}&towerOrWing=C", staffToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/intake/carriers?societyId={societyId}", staffToken, null);

        var photoId = Guid.NewGuid().ToString();
        await SendOkAsync(HttpMethod.Post, "/api/v2/intake/photos/base64", staffToken, new
        {
            clientPhotoId = photoId,
            imageBase64 = TinyJpeg,
            contentType = "image/jpeg",
        });
        await UploadMultipartPhotoAsync(staffToken, Guid.NewGuid().ToString());

        var intake = await ConfirmIntakeAsync(staffToken, staff.UserId, societyId, residentId, suffix, "RS" + suffix.ToUpperInvariant(), photoId, "C", "303");
        await SendOkAsync(HttpMethod.Post, "/api/v2/intake/photos/link", staffToken, new { clientPhotoId = photoId, intakeId = intake.IntakeId, packageId = intake.PackageId });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{intake.PackageId}/shelf", staffToken, new { shelfCode = "C-01-1", isColdStorage = false });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{intake.PackageId}/custody-transfer", staffToken, new { toZone = "Tower C cage", locationLabel = "C-01-1", notes = "Moved for route" });
        await SendOkAsync(HttpMethod.Put, $"/api/v2/societies/{societyId}/delivery-slot-windows", adminToken, new
        {
            windows = new object[]
            {
                new { startTime = "09:00", endTime = "12:00", label = "Morning", capacity = 5, isDefault = true, sortOrder = 1, isActive = true },
                new { startTime = "15:00", endTime = "18:00", label = "Afternoon", capacity = 5, isDefault = false, sortOrder = 2, isActive = true },
            },
        });
        await BookFirstAvailableSlotAsync(staffToken, societyId, residentId, intake.PackageId);
        var otpBody = await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/otp", staffToken, new { });
        var collectionOtp = ReadString(otpBody, "otp") ?? "123456";
        await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/tower-route/start", staffToken, new { towerWing = "C" });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/tower-route/arrived", staffToken, new { towerWing = "C", floor = 3 });

        var residentToken = await LoginAndConsentAsync(phone, residentId);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/profile", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/consent-status", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/packages", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/packages/{intake.PackageId}", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/history", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/overdue-reminders", residentToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/overdue-reminder-dismissals", residentToken, new { packageIds = new[] { intake.PackageId } });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/data-rights-requests", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/erasure-requests/current", residentToken, null);
        await TryGetAsync($"/api/v2/residents/{residentId}/packages/{intake.PackageId}/arrival-photo-url", residentToken);
        await TryGetAsync($"/api/v2/residents/{residentId}/packages/{intake.PackageId}/arrival-photo", residentToken);
        await TryGetAsync($"/api/v2/packages/{intake.PackageId}/arrival-photo", staffToken);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/packages/{intake.PackageId}/authorized-collector", residentToken, new
        {
            collectorName = "Neha Shah",
            collectorPhone = "9876500022",
            note = "Neighbour",
        });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/packages/{intake.PackageId}/authorized-collector/revoke", residentToken, null);

        await SendOkAsync(HttpMethod.Post, "/api/v2/scans/handover", staffToken, new { code = intake.PackageId.ToString(), notes = "Counter handover" });
        await SendAllowingClientErrorAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/verify-otp", staffToken, new { code = collectionOtp });

        var rejectPhone = "95" + Digits(suffix, '5');
        var rejectResidentId = await AddResidentAsync(societyId, rejectPhone, suffix + "r");
        var rejectToken = await LoginAndConsentAsync(rejectPhone, rejectResidentId);
        var rightsId = ReadGuid(await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{rejectResidentId}/data-rights-requests", rejectToken, new
        {
            requestType = "Access",
            detail = "Please send a copy",
        }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/data-rights-requests/{rightsId}/reject", adminToken, new { note = "Duplicate request" });
        var erasure = await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{rejectResidentId}/erasure-requests", rejectToken, new { confirmed = true });
        var erasureId = ReadGuid(erasure, "id");
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/societies/{societyId}/erasure-requests", adminToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/erasure-requests/{erasureId}/reject", adminToken, new { note = "Resident asked to keep the account" });

        var approvePhone = "96" + Digits(suffix, '6');
        var approveResidentId = await AddResidentAsync(societyId, approvePhone, suffix + "e");
        var approveToken = await LoginAndConsentAsync(approvePhone, approveResidentId);
        var approveErasure = await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{approveResidentId}/erasure-requests", approveToken, new { confirmed = true });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/erasure-requests/{ReadGuid(approveErasure, "id")}/approve", adminToken, new { note = "Approved for isolated test resident" });

        var users = await SendOkAsync(HttpMethod.Get, "/api/v2/users?residentsOnly=true", adminToken, null);
        var residentUserId = FindUserId(users, rejectPhone);
        if (residentUserId != Guid.Empty)
        {
            await SendOkAsync(HttpMethod.Put, $"/api/v2/users/residents/{residentUserId}", adminToken, new
            {
                username = "Surface Resident " + suffix + "r",
                phoneNumber = rejectPhone,
                towerWing = "C",
                unitNumber = "304",
                status = "Active",
                societyId,
            });
        }

        await SendOkAsync(HttpMethod.Get, "/api/v2/users", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/societies", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/societies/{societyId}", adminToken, null);
        await SendAsync(HttpMethod.Get, $"/api/v2/societies/getsocietybyid/{societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/societies/{societyId}/shelves", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/support/config", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/support/sla-targets", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/support/requests?residentId={residentId}", residentToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/support/sla-targets", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/summary?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/weekly-trend?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/courier-split?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/top-scanners?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/dashboard/recent-activity?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/audit/packages?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/audit/packages/{intake.PackageId}/timeline?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/analytics/reports/summary?societyId={societyId}", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/delivery-slots/availability?societyId={societyId}&packageId={intake.PackageId}", residentToken, null);
        await SendOkAsync(HttpMethod.Post, "/api/v2/webhooks/fast2sms", null, new { request_id = "missing-" + suffix, status = "DELIVRD", mobile = phone });
        await SendAllowingClientErrorAsync(HttpMethod.Post, $"/api/v2/packages/{intake.PackageId}/cod/approve", residentToken, null);
        await SendAllowingClientErrorAsync(HttpMethod.Post, $"/api/v2/packages/{intake.PackageId}/cod/reject", residentToken, null);
        await SendAllowingClientErrorAsync(HttpMethod.Post, "/api/v2/auth/platform/mfa/verify", null, new { mfaToken = "missing", code = "000000" });
        await SendAllowingClientErrorAsync(HttpMethod.Post, "/api/v2/auth/platform/password/change", adminToken, new { currentPassword = "wrong-password", newPassword = "Staff@1234" });
        await SendOkAsync(HttpMethod.Post, "/api/v2/auth/resident/logout", residentToken, null);
        await SendAsync(HttpMethod.Get, $"/api/v2/residents/getresidentbyid/{residentId}", staffToken, null);
    }

    private async Task BookFirstAvailableSlotAsync(string token, Guid societyId, Guid residentId, Guid packageId)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        await SendOkAsync(HttpMethod.Get, $"/api/v2/delivery-slots/availability?societyId={societyId}&date={day:yyyy-MM-dd}&packageId={packageId}", token, null);
        var start = day.ToDateTime(new TimeOnly(15, 0), DateTimeKind.Utc);
        var end = day.ToDateTime(new TimeOnly(18, 0), DateTimeKind.Utc);

        await SendOkAsync(HttpMethod.Post, "/api/v2/delivery-slots", token, new
        {
            societyId,
            residentId,
            packageId,
            windowStart = start,
            windowEnd = end,
            notes = "Door window",
            preferredDeliveryMethod = "DoorDelivery",
        });
    }

    private async Task UploadMultipartPhotoAsync(string staffToken, string photoId)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(photoId), "clientPhotoId");
        var file = new ByteArrayContent(Convert.FromBase64String(TinyJpeg));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        content.Add(file, "file", "parcel.jpg");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/intake/photos")
        {
            Content = content,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staffToken);
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
    }

    private async Task<(Guid IntakeId, Guid PackageId)> ConfirmIntakeAsync(
        string staffToken,
        Guid staffUserId,
        Guid societyId,
        Guid residentId,
        string suffix,
        string awb,
        string photoId,
        string tower,
        string flat)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/intake/confirm")
        {
            Content = JsonContent.Create(new
            {
                clientRequestId = "surface-" + suffix,
                clientPhotoId = photoId,
                tower,
                flatNumber = flat,
                recipientName = "Surface " + suffix,
                courier = "Delhivery",
                awb,
                residentId,
                societyId,
                staffUserId,
                matchStatus = "MATCHED",
                category = "Parcel",
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staffToken);
        var response = await _client.SendAsync(request);
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (ReadGuid(body, "intakeId"), ReadGuid(body, "packageId"));
    }

    private async Task<JsonElement> SendOkAsync(HttpMethod method, string url, string? token, object? body)
    {
        var (status, text, json) = await SendAsync(method, url, token, body);
        Assert.True((int)status is >= 200 and <= 299, $"{url} => {(int)status}: {text}");
        return json;
    }

    private async Task SendAllowingClientErrorAsync(HttpMethod method, string url, string? token, object? body)
    {
        var (status, text, _) = await SendAsync(method, url, token, body);
        Assert.True((int)status < 500, $"{url} => {(int)status}: {text}");
    }

    private async Task TryGetAsync(string url, string token)
    {
        var (status, text, _) = await SendAsync(HttpMethod.Get, url, token, null);
        Assert.True((int)status < 500, $"{url} => {(int)status}: {text}");
    }

    private async Task<(HttpStatusCode Status, string Text, JsonElement Json)> SendAsync(HttpMethod method, string url, string? token, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        JsonElement json = default;
        if (!string.IsNullOrWhiteSpace(text) && text[0] is '{' or '[')
        {
            json = JsonSerializer.Deserialize<JsonElement>(text, Json);
        }

        return (response.StatusCode, text, json);
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new { username = "platform.admin", password = "Staff@123" });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "accessToken")!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string suffix)
    {
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/societies", adminToken, new
        {
            name = "Surface Extra " + suffix,
            contactEmail = $"surface-extra-{suffix}@example.com",
            phone = "9800000006",
            address = new { street = "6 Test Street", city = "Bengaluru", state = "KA", zipCode = "560001", country = "IN" },
        });
        return ReadGuid(body, "id");
    }

    private async Task<(string Username, string Password, Guid UserId)> InviteStaffAsync(string adminToken, Guid societyId, string suffix)
    {
        var username = "surface-extra-" + suffix;
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.com",
            phoneNumber = "88" + Digits(suffix, '1'),
            role = "Staff",
            password = "Staff@123",
            societyId,
        });
        return (username, "Staff@123", ReadGuid(body, "id"));
    }

    private async Task<Guid> AddResidentAsync(Guid societyId, string phone, string suffix)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/residents/addresident", new
        {
            societyId,
            userId = Guid.Empty,
            fullname = "Surface Resident " + suffix,
            phoneNo = phone,
            towerWing = "C",
            flatnumber = "303",
            isMember = true,
            isActive = true,
            consent = new { coreService = true, marketing = false, analytics = false, noticeVersion = "2026-12-18b", policyVersion = "2026-12-18b", channel = "Web" },
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return ReadGuid(JsonSerializer.Deserialize<JsonElement>(text, Json), "id");
    }

    private async Task<Guid> CreateShelfAsync(string adminToken, Guid societyId, string code)
    {
        var body = await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/shelves", adminToken, new
        {
            code,
            towerOrWing = "C",
            isColdStorage = false,
            capacity = 2,
            zone = "C",
            aisle = "01",
            tier = 1,
            isReturnShelf = false,
        });
        return ReadGuid(body, "id");
    }

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "token")!;
    }

    private async Task<string> LoginAndConsentAsync(string phone, Guid residentId)
    {
        var otpResponse = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/request", new { phoneNumber = phone });
        var otpBody = await ReadAsync(otpResponse);
        var otp = ReadString(otpBody, "otp") ?? "123456";
        var verify = await _client.PostAsJsonAsync("/api/v2/auth/resident/otp/verify", new { phoneNumber = phone, otp });
        var verifyBody = await ReadAsync(verify);
        var token = ReadString(verifyBody, "token")!;
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/consent", token, new
        {
            coreService = true,
            marketing = false,
            analytics = false,
            noticeVersion = "2026-12-18b",
            policyVersion = "2026-12-18b",
            channel = "Mobile",
        });
        return token;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static string Digits(string suffix, char pad) =>
        new string(suffix.Where(char.IsDigit).ToArray()).PadRight(8, pad)[..8];

    private static string? ReadString(JsonElement body, string name)
    {
        if (body.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        if (body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        var pascal = char.ToUpperInvariant(name[0]) + name[1..];
        return body.TryGetProperty(pascal, out var alt) && alt.ValueKind == JsonValueKind.String ? alt.GetString() : null;
    }

    private static Guid ReadGuid(JsonElement body, string name)
    {
        if (body.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            Assert.Fail($"Missing guid '{name}'.");
        }

        if (body.TryGetProperty(name, out var value) && value.TryGetGuid(out var id))
        {
            return id;
        }

        var text = ReadString(body, name);
        Assert.True(Guid.TryParse(text, CultureInfo.InvariantCulture, out var parsed), $"Missing guid '{name}'.");
        return parsed;
    }

    private static Guid FindUserId(JsonElement users, string phone)
    {
        if (users.ValueKind != JsonValueKind.Array)
        {
            return Guid.Empty;
        }

        foreach (var user in users.EnumerateArray())
        {
            var userPhone = ReadString(user, "phoneNumber") ?? ReadString(user, "phone");
            if (string.Equals(userPhone, phone, StringComparison.Ordinal) ||
                (userPhone is not null && userPhone.Contains(phone, StringComparison.Ordinal)))
            {
                return ReadGuid(user, "id");
            }
        }

        return Guid.Empty;
    }
}
