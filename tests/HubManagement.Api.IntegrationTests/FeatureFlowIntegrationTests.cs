using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace HubManagement.Api.IntegrationTests;

[Collection("ApiHost")]
public sealed class FeatureFlowIntegrationTests
{
    private const string TinyJpeg =
        "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAP//////////////////////////////////////////////////////////////////////////////////////wgALCAABAAEBAREA/8QAFAABAAAAAAAAAAAAAAAAAAAACf/aAAgBAQABPxA=";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;

    public FeatureFlowIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task FeatureFlow_CoversReturnsSlotsUsersRightsSupportAndOffboardExport()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginPlatformAdminAsync();
        var societyId = await CreateSocietyAsync(adminToken, "Feature " + suffix, suffix);
        var staff = await InviteStaffAsync(adminToken, societyId, suffix);
        var phone = "93" + Digits(suffix, '6');
        var residentId = await AddResidentAsync(societyId, phone, suffix);
        await CreateShelfAsync(adminToken, societyId, "A-01-1", "A", false);
        await CreateShelfAsync(adminToken, societyId, "R-01-1", "A", true);

        var staffToken = await LoginStaffAsync(staff.Username, staff.Password);
        var intake = await ConfirmIntakeAsync(staffToken, staff.UserId, societyId, residentId, suffix, "DL" + suffix.ToUpperInvariant());
        var packageId = intake.PackageId;
        await SendOkAsync(HttpMethod.Post, $"/api/v2/intake/{intake.IntakeId}/damage", staffToken, new { imageBase64 = TinyJpeg, note = "Corner crushed" });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/shelf", staffToken, new { shelfCode = "A-01-1", isColdStorage = false });

        var residentToken = await LoginAndConsentAsync(phone, residentId);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/packages/{packageId}/authorized-collector", residentToken, new
        {
            collectorName = "Ravi Kumar",
            collectorPhone = "9876500011",
            note = "Brother",
        });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/packages/{packageId}/authorized-collector", residentToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/delivery-slot-windows", adminToken, null, HttpMethod.Put, new
        {
            windows = new[]
            {
                new { startTime = "09:00", endTime = "12:00", label = "Morning", capacity = 5, isDefault = true, sortOrder = 1, isActive = true },
            },
        });

        await SendOkAsync(HttpMethod.Put, $"/api/v2/packages/{packageId}/dispatch", staffToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/re-shelve-failed-delivery", staffToken, new { shelfCode = "A-01-1" });
        await SendOkAsync(HttpMethod.Put, $"/api/v2/packages/{packageId}/dispatch", staffToken, null);
        var otp = await ReadPickupOtpAsync(staffToken, packageId);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/deliver", staffToken, new { token = otp, method = "CounterPickup" });

        var returnId = ReadGuid(await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/returns", residentToken, new
        {
            residentId,
            reason = "NotAsExpected",
            note = "Wrong size",
        }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/returns/{returnId}/photos", residentToken, new { imageBase64 = TinyJpeg, sortOrder = 0 });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/returns/{returnId}/receive", staffToken, new { staffUserId = staff.UserId });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/returns/{returnId}/shelf", staffToken, new { shelfCode = "R-01-1", staffUserId = staff.UserId });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/returns/{returnId}", staffToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/packages/{packageId}/return", staffToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/returns/{returnId}/courier-pickup", staffToken, new { note = "Collected", awb = "RET" + suffix, staffUserId = staff.UserId });

        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/vacationhold", residentToken, new
        {
            societyId,
            startDate = DateTime.UtcNow.Date.AddDays(2),
            endDate = DateTime.UtcNow.Date.AddDays(4),
            isActive = true,
        });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/residents/{residentId}/vacationhold", residentToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/vacationhold/cancel", residentToken, null);

        var rightsId = ReadGuid(await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/data-rights-requests", residentToken, new
        {
            requestType = "Access",
            detail = "Please send my profile",
        }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/data-rights-requests/{rightsId}/acknowledge", adminToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/data-rights-requests/{rightsId}/complete", adminToken, new { note = "Access pack ready" });
        var accessExport = await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/data-rights-requests/{rightsId}/access-export", adminToken, new { confirmed = true });
        await RedeemDownloadAsync(adminToken, accessExport);

        var correctionId = ReadGuid(await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/data-rights-requests", residentToken, new
        {
            requestType = "Correction",
            fullName = "Resident Updated " + suffix,
            phoneNumber = phone,
            towerWing = "A",
            flatNumber = "102",
        }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/data-rights-requests/{correctionId}/acknowledge", adminToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/residents/{residentId}/data-rights-requests/{correctionId}/apply-correction", residentToken, null);

        var ticketId = ReadGuid(await SendOkAsync(HttpMethod.Post, "/api/v2/support/requests", residentToken, new
        {
            residentId,
            societyId,
            subject = "Pickup delay " + suffix,
            category = "Delivery",
            urgency = "Normal",
            message = "The parcel is still waiting.",
            residentPhone = phone,
        }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/support/requests/{ticketId}/first-response", adminToken, null);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/support/requests/{ticketId}/resolve", adminToken, null);

        var courierId = ReadGuid(await SendOkAsync(HttpMethod.Post, "/api/v2/couriers", adminToken, new
        {
            societyId,
            carrierName = "Delhivery",
            agentName = "Agent " + suffix,
            phone = "92" + Digits(suffix, '7'),
            vehicleNumber = "KA01CD1234",
            employeeOrBadgeNumber = "C-" + suffix,
        }), "id");
        await SendOkAsync(HttpMethod.Put, $"/api/v2/couriers/{courierId}", adminToken, new { carrierName = "Delhivery", agentName = "Agent Updated", phone = "92" + Digits(suffix, '7'), isActive = true });
        var blacklistId = ReadGuid(await SendOkAsync(HttpMethod.Post, $"/api/v2/couriers/{courierId}/blacklist", adminToken, new { reason = "Repeated no-show" }), "id");
        await SendOkAsync(HttpMethod.Post, $"/api/v2/couriers/blacklist/{blacklistId}/lift", adminToken, null);

        var faqId = ReadGuid(await SendOkAsync(HttpMethod.Post, "/api/v2/admin/faqs", adminToken, new
        {
            category = "Returns",
            question = "How do I return parcel " + suffix + "?",
            answer = "Request the return from the resident package screen.",
            sortOrder = 2,
            isPublished = true,
        }), "id");
        await SendOkAsync(HttpMethod.Put, $"/api/v2/admin/faqs/{faqId}", adminToken, new
        {
            category = "Returns",
            question = "How do I return parcel " + suffix + "?",
            answer = "Hand the parcel back at the hub desk.",
            sortOrder = 3,
            isPublished = true,
        });
        await SendOkAsync(HttpMethod.Delete, $"/api/v2/admin/faqs/{faqId}", adminToken, null);

        await SendOkAsync(HttpMethod.Put, $"/api/v2/users/{staff.UserId}", adminToken, new
        {
            username = staff.Username,
            email = staff.Username + "@example.com",
            phoneNumber = "91" + Digits(suffix, '8'),
            role = "Staff",
            status = "Active",
            societyId,
        });
        await SendOkAsync(HttpMethod.Post, "/api/v2/users", adminToken, new
        {
            username = "created-" + suffix,
            email = $"created-{suffix}@example.com",
            societyId,
            phoneNumber = "90" + Digits(suffix, '9'),
            role = "Staff",
            status = "Active",
            password = "Staff@123",
        });
        await SendOkAsync(HttpMethod.Put, $"/api/v2/societies/{societyId}", adminToken, new
        {
            name = "Feature Updated " + suffix,
            contactEmail = $"feature-{suffix}@example.com",
            phone = "9800000004",
            address = new { street = "5 Test Street", city = "Bengaluru", state = "KA", zipCode = "560001", country = "IN" },
            deliveredPackageRetentionMonths = 18,
            deliveredPackagePostRetentionAction = "Anonymise",
        });
        await SendOkAsync(HttpMethod.Put, $"/api/v2/societies/{societyId}/retention-policy", adminToken, new
        {
            deliveredPackageRetentionMonths = 12,
            deliveredPackagePostRetentionAction = "Anonymise",
        });
        await ImportResidentAsync(adminToken, societyId, suffix);
        await SendOkAsync(HttpMethod.Post, "/api/v2/analytics/rollup", adminToken, null);
        var export = await SendOkAsync(HttpMethod.Post, "/api/v2/analytics/audit/packages/export", adminToken, new { confirmed = true, societyId, packageId });
        await RedeemDownloadAsync(adminToken, export);

        await SendOkAsync(HttpMethod.Post, "/api/v2/auth/platform/password/forgot", null, new { usernameOrEmail = "platform.admin" });
        await SendOkAsync(HttpMethod.Post, "/api/v2/auth/platform/username/forgot", null, new { email = "majid.akhter@pharmarena-x.com" });
        await SendOkAsync(HttpMethod.Post, "/api/v2/scans/receive", staffToken, new
        {
            vendor = "Delhivery",
            rawCode = "SC" + suffix.ToUpperInvariant() + "99",
            residentId,
            societyId,
            staffUserId = staff.UserId,
            tower = "A",
            flatNumber = "101",
            recipientName = "Resident " + suffix,
        });
        await SendOkAsync(HttpMethod.Post, $"/api/v2/intake/batch-intake", staffToken, new
        {
            items = new[]
            {
                new
                {
                    clientRequestId = "batch-" + suffix,
                    tower = "A",
                    flatNumber = "101",
                    recipientName = "Resident " + suffix,
                    courier = "Delhivery",
                    awb = "BT" + suffix.ToUpperInvariant(),
                    residentId,
                    societyId,
                    staffUserId = staff.UserId,
                    matchStatus = "MATCHED",
                    category = "Parcel",
                },
            },
        });

        var offboardSocietyId = await CreateSocietyAsync(adminToken, "Offboard " + suffix, suffix + "z");
        var offboardExport = await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/societies/{offboardSocietyId}/offboard/export", adminToken, new { confirmed = true, societyId = offboardSocietyId });
        await RedeemDownloadAsync(adminToken, offboardExport);
        await SendOkAsync(HttpMethod.Post, $"/api/v2/admin/societies/{offboardSocietyId}/offboard/cool-off", adminToken, new
        {
            confirmSocietyName = "Offboard " + suffix,
            coolOffDays = 30,
        });
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/societies/{offboardSocietyId}/offboard", adminToken, null);
        await SendOkAsync(HttpMethod.Get, $"/api/v2/admin/societies/{offboardSocietyId}/offboard/audit", adminToken, null);
    }

    private async Task RedeemDownloadAsync(string adminToken, JsonElement export)
    {
        var download = ReadString(export, "downloadPath") ?? ReadString(export, "downloadUrl") ?? ReadString(export, "url");
        if (string.IsNullOrWhiteSpace(download))
        {
            return;
        }

        await SendOkAsync(HttpMethod.Get, download.StartsWith('/') ? download : "/api/v2/admin/exports/" + download.Split('/')[^1], adminToken, null);
    }

    private async Task<JsonElement> SendOkAsync(HttpMethod method, string url, string? token, object? body, HttpMethod? overrideMethod = null, object? overrideBody = null)
    {
        using var request = new HttpRequestMessage(overrideMethod ?? method, url);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var payload = overrideBody ?? body;
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload);
        }

        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} => {(int)response.StatusCode}: {text}");
        if (string.IsNullOrWhiteSpace(text) || text[0] is not ('{' or '['))
        {
            return default;
        }

        return JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private async Task<string> LoginPlatformAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/platform/login", new { username = "platform.admin", password = "Staff@123" });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "accessToken")!;
    }

    private async Task<Guid> CreateSocietyAsync(string adminToken, string name, string suffix)
    {
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/societies", adminToken, new
        {
            name,
            contactEmail = $"feature-{suffix}@example.com",
            phone = "9800000005",
            address = new { street = "4 Test Street", city = "Bengaluru", state = "KA", zipCode = "560001", country = "IN" },
        });
        return ReadGuid(body, "id");
    }

    private async Task<(string Username, string Password, Guid UserId)> InviteStaffAsync(string adminToken, Guid societyId, string suffix)
    {
        var username = "feature-" + suffix;
        var body = await SendOkAsync(HttpMethod.Post, "/api/v2/users/invite", adminToken, new
        {
            username,
            email = $"{username}@example.com",
            phoneNumber = "89" + Digits(suffix, '1'),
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
            fullname = "Resident " + suffix,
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

    private async Task CreateShelfAsync(string adminToken, Guid societyId, string code, string tower, bool isReturnShelf)
    {
        await SendOkAsync(HttpMethod.Post, $"/api/v2/societies/{societyId}/shelves", adminToken, new
        {
            code,
            towerOrWing = tower,
            isColdStorage = false,
            capacity = 2,
            zone = tower,
            aisle = "01",
            tier = 1,
            isReturnShelf,
        });
    }

    private async Task<string> LoginStaffAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v2/auth/staff/login", new { username, password });
        var body = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadString(body, "token")!;
    }

    private async Task<(Guid IntakeId, Guid PackageId)> ConfirmIntakeAsync(string staffToken, Guid staffUserId, Guid societyId, Guid residentId, string suffix, string awb)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/intake/confirm")
        {
            Content = JsonContent.Create(new
            {
                clientRequestId = "feature-" + suffix,
                tower = "A",
                flatNumber = "101",
                recipientName = "Resident " + suffix,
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

    private async Task<string> ReadPickupOtpAsync(string staffToken, Guid packageId)
    {
        var body = await SendOkAsync(HttpMethod.Post, $"/api/v2/packages/{packageId}/pickup-otp", staffToken, null);
        return ReadString(body, "pickupOtp")!;
    }

    private async Task ImportResidentAsync(string adminToken, Guid societyId, string suffix)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(societyId.ToString()), "societyId");
        var csv = "fullName,phone,towerWing,flatNumber,isMember\nImported " + suffix + ",91" + Digits(suffix, '2') + ",A,303,true\n";
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", "residents.csv");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/users/residents/import") { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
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
        if (body.TryGetProperty(name, out var value) && value.TryGetGuid(out var id))
        {
            return id;
        }

        var text = ReadString(body, name);
        Assert.True(Guid.TryParse(text, out var parsed), $"Missing guid '{name}'.");
        return parsed;
    }
}
