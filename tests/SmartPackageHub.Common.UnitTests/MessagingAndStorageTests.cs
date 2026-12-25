using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Extension;
using SmartPackageHub.Common.Services.Messaging.Models;
using SmartPackageHub.Common.Services.Messaging.Services;
using SmartPackageHub.Common.Services.Storage.Services;

namespace SmartPackageHub.Common.UnitTests;

public sealed class MessagingAndStorageTests
{
    [Fact]
    public async Task Fast2Sms_BypassesWhenDisabledAndRejectsPromoOrBadPhone()
    {
        var disabled = CreateClient(new Fast2SmsOptions { Enabled = false }, HttpStatusCode.OK, """{"return":true}""");
        var bypass = await disabled.SendAsync(new SmsSendRequest("9876543210", "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.", "k1"));
        Assert.True(bypass.Succeeded);

        var live = CreateClient(LiveOptions(), HttpStatusCode.OK, """{"return":true,"request_id":"r1"}""");
        var promo = await live.SendAsync(new SmsSendRequest("9876543210", "Limited time discount offer", "k2"));
        Assert.False(promo.Succeeded);
        var badPhone = await live.SendAsync(new SmsSendRequest("123", "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.", "k3"));
        Assert.False(badPhone.Succeeded);
    }

    [Fact]
    public async Task Fast2Sms_SendsQuickAndDltRoutesAndParsesProviderFailures()
    {
        var ok = CreateClient(LiveOptions(), HttpStatusCode.OK, """{"return":true,"request_id":"req-9"}""");
        var sent = await ok.SendAsync(new SmsSendRequest(
            "9876543210",
            "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.",
            "idem-1",
            UserDefinedFields: new Dictionary<string, string>(StringComparer.Ordinal) { ["udf2"] = "hub" }));
        Assert.True(sent.Succeeded);
        Assert.Equal("req-9", sent.ProviderRequestId);

        var dltOptions = LiveOptions();
        dltOptions.Route = "dlt";
        dltOptions.PrincipalEntityId = "PE123";
        dltOptions.SenderId = "SHPOTP";
        dltOptions.DltTemplates.LoginOtp = "TMP1";
        var dlt = CreateClient(dltOptions, HttpStatusCode.OK, """{"return":true,"request_id":"dlt-1"}""");
        var dltSent = await dlt.SendAsync(new SmsSendRequest(
            "+919876543210",
            "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.",
            "idem-2",
            TemplateKey: "LoginOtp",
            DltVariableValues: "123456|5"));
        Assert.True(dltSent.Succeeded);

        var missingTemplate = CreateClient(dltOptions, HttpStatusCode.OK, """{"return":true}""");
        var blocked = await missingTemplate.SendAsync(new SmsSendRequest("9876543210", "hello there", "idem-3"));
        Assert.False(blocked.Succeeded);

        var failed = CreateClient(LiveOptions(), HttpStatusCode.BadRequest, """{"return":false,"message":["no credit"]}""");
        var providerFail = await failed.SendAsync(new SmsSendRequest("9876543210", "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.", "idem-4"));
        Assert.False(providerFail.Succeeded);
        Assert.Contains("no credit", providerFail.ErrorMessage, StringComparison.Ordinal);

        var nonJson = CreateClient(LiveOptions(), HttpStatusCode.OK, "not-json");
        var parsed = await nonJson.SendAsync(new SmsSendRequest("9876543210", "Smart Package Hub login OTP 123456. Valid 5 min. Do not share.", "idem-5"));
        Assert.False(parsed.Succeeded);
    }

    [Fact]
    public async Task LocalBlobPhotoStore_SavesReadsLinksAndDeletes()
    {
        var root = Path.Combine(Path.GetTempPath(), "sph-photo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var environment = new Mock<IHostEnvironment>();
            environment.SetupGet(e => e.ContentRootPath).Returns(root);
            var store = new LocalBlobPhotoStore(environment.Object);
            var photoId = Guid.NewGuid().ToString("D");
            var bytes = new byte[] { 1, 2, 3, 4 };

            var saved = await store.SaveAsync(photoId, bytes, "image/jpeg");
            var again = await store.SaveAsync(photoId, bytes, "");
            Assert.Equal(saved.StorageKey, again.StorageKey);
            Assert.NotNull(await store.FindAsync(photoId));
            Assert.Null(await store.FindAsync("not-a-guid"));

            var intakeId = Guid.NewGuid();
            var packageId = Guid.NewGuid();
            await store.WriteLinkAsync(photoId, intakeId, packageId);
            var link = await store.ReadLinkAsync(photoId);
            Assert.Equal(intakeId, link!.Value.IntakeId);

            var damage = await store.SaveDamageAsync(intakeId, bytes);
            var returned = await store.SaveReturnAsync(Guid.NewGuid(), 0, bytes);
            var png = await store.SaveHandoverAsync(Guid.NewGuid(), "signature", bytes, "image/png");
            var svg = await store.SaveHandoverAsync(Guid.NewGuid(), "", bytes, "image/svg+xml");
            Assert.EndsWith(".png", png, StringComparison.Ordinal);
            Assert.EndsWith(".svg", svg, StringComparison.Ordinal);
            Assert.NotNull(await store.ReadBytesAsync(saved.StorageKey));
            Assert.Null(await store.ReadBytesAsync("missing.jpg"));
            Assert.Null(await store.CreateReadUrlAsync(saved.StorageKey, TimeSpan.FromMinutes(1)));

            await store.DeleteAsync(saved.StorageKey);
            await store.DeleteAsync(damage);
            await store.DeleteAsync(returned);
            await store.DeleteAsync("purged");
            await store.DeleteAsync(" ");
            Assert.Null(await store.ReadBytesAsync(saved.StorageKey));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync("bad", bytes, "image/jpeg"));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task HealthChecks_WriteJsonReport()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHealthChecks();
        await using var app = builder.Build();
        app.UseRouting();
        app.UseHealthChecks();
        await app.StartAsync();
        try
        {
            var address = app.Urls.First();
            using var client = new HttpClient();
            var response = await client.GetAsync(address.TrimEnd('/') + "/health");
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Healthy", body, StringComparison.Ordinal);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private static Fast2SmsOptions LiveOptions() => new()
    {
        Enabled = true,
        ApiKey = "live-test-key",
        Route = "q",
    };

    private static Fast2SmsClient CreateClient(Fast2SmsOptions options, HttpStatusCode status, string body)
    {
        var handler = new StubHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://www.fast2sms.com") };
        return new Fast2SmsClient(http, Options.Create(options), NullLogger<Fast2SmsClient>.Instance);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json"),
            });
    }
}
