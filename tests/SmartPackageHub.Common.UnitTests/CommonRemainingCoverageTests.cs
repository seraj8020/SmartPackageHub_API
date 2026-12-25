using System.Net;
using BankingAppDDD.Common.Redis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Extension;
using SmartPackageHub.Common.Services.Messaging;
using SmartPackageHub.Common.Services.Messaging.Abstractions;
using SmartPackageHub.Common.Services.Messaging.Models;
using SmartPackageHub.Common.Services.Messaging.Services;
using SmartPackageHub.Common.Services.Ops.Services;
using SmartPackageHub.Common.Services.Storage.Options;
using SmartPackageHub.Common.Services.Storage.Services;

namespace SmartPackageHub.Common.UnitTests;

public sealed class CommonRemainingCoverageTests
{
    [Fact]
    public void RedisAndPhotoRegistration_RequireConfigurationAndUseLocalStore()
    {
        var missing = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => missing.AddRedis());

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["redis:ConnectionString"] = "localhost:6379",
                ["redis:Instance"] = "sph:",
                ["ParcelPhotoStorage:Provider"] = "Local",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddRedis();
        services.AddParcelPhotoStore(configuration);
        services.AddLocalParcelPhotoStore();
        Assert.Contains(services, item => item.ServiceType == typeof(SmartPackageHub.Common.Services.Storage.Abstractions.IParcelPhotoStore));

        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddParcelPhotoStore(null!));
        Assert.Throws<InvalidOperationException>(() => new GcsParcelPhotoStore(
            Options.Create(new ParcelPhotoStorageOptions { Provider = "Gcs", Bucket = " " }),
            NullLogger<GcsParcelPhotoStore>.Instance));
    }

    [Fact]
    public async Task OpsAlerterAndEmail_CoverDisabledAndFailureBranches()
    {
        var email = new Mock<IEmailSender>();
        email.Setup(sender => sender.SendAsync(It.IsAny<EmailSendRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("smtp down"));
        var http = new Mock<IHttpClientFactory>();
        http.Setup(factory => factory.CreateClient(nameof(OpsJobAlerter))).Returns(new HttpClient(new FailingHandler()));
        var alerter = new OpsJobAlerter(
            email.Object,
            http.Object,
            new FixedMonitor<OpsJobAlertOptions>(new OpsJobAlertOptions
            {
                AlertEmail = "ops@example.com",
                AlertWebhookUrl = new Uri("http://127.0.0.1:9/alert"),
            }),
            new FixedMonitor<EmailOptions>(new EmailOptions { Enabled = true }),
            NullLogger<OpsJobAlerter>.Instance);

        await alerter.NotifyFailureAsync("rollup", "failed", new InvalidOperationException("boom"), CancellationToken.None);
        email.Verify(sender => sender.SendAsync(It.IsAny<EmailSendRequest>(), It.IsAny<CancellationToken>()), Times.Once);

        var quiet = new OpsJobAlerter(
            email.Object,
            http.Object,
            new FixedMonitor<OpsJobAlertOptions>(new OpsJobAlertOptions { AlertWebhookUrl = new Uri("/relative", UriKind.Relative) }),
            new FixedMonitor<EmailOptions>(new EmailOptions { Enabled = false }),
            NullLogger<OpsJobAlerter>.Instance);
        await quiet.NotifyFailureAsync("rollup", "failed", null, CancellationToken.None);

        var sender = new SmtpEmailSender(
            Options.Create(new EmailOptions { Enabled = true, Transport = "fax" }),
            http.Object,
            NullLogger<SmtpEmailSender>.Instance);
        var missingTo = await sender.SendAsync(new EmailSendRequest(" ", "Subject", "Body"));
        Assert.False(missingTo.Succeeded);
        var unsupported = await sender.SendAsync(new EmailSendRequest("ops@example.com", "Subject", "Body"));
        Assert.Contains("Unsupported", unsupported.ErrorMessage, StringComparison.Ordinal);

        var disabled = new SmtpEmailSender(
            Options.Create(new EmailOptions { Enabled = false }),
            http.Object,
            NullLogger<SmtpEmailSender>.Instance);
        var logged = await disabled.SendAsync(new EmailSendRequest("ops@example.com", "Subject", "Body", IdempotencyKey: "dev-1"));
        Assert.True(logged.Succeeded);
    }

    [Fact]
    public void SmsTemplates_RecoverDltVariablesAndTruncateAlerts()
    {
        var alert = TransactionalSmsTemplates.ServiceAlert(new string('s', 120), "PKG|1");
        Assert.Contains("...", alert.Body, StringComparison.Ordinal);
        Assert.Equal(string.Empty, TransactionalSmsTemplates.ResolveDltTemplateKey(" "));
        Assert.Equal("LoginOtp", TransactionalSmsTemplates.ResolveDltTemplateKey("LoginOtp"));
        Assert.Equal("PickupOtp", TransactionalSmsTemplates.ResolveDltTemplateKey("PickupOtp"));

        var login = TransactionalSmsTemplates.LoginOtp("123456", 5);
        Assert.Equal("123456|5", TransactionalSmsTemplates.TryRecoverDltVariables(login.TemplateKey, login.Body));
        var pickup = TransactionalSmsTemplates.PickupOtp("654321", "DL12345678", "7 days");
        Assert.Contains("654321", TransactionalSmsTemplates.TryRecoverDltVariables(pickup.TemplateKey, pickup.Body), StringComparison.Ordinal);
        var ready = TransactionalSmsTemplates.ServiceAlert("Package waiting", "PKG1");
        Assert.Contains("PKG1", TransactionalSmsTemplates.TryRecoverDltVariables("ParcelReady", ready.Body), StringComparison.Ordinal);
        Assert.Null(TransactionalSmsTemplates.TryRecoverDltVariables("LoginOtp", " "));
        Assert.Equal("111222", TransactionalSmsTemplates.TryRecoverDltVariables("Unknown", "code 111222 end"));
        Assert.Null(TransactionalSmsTemplates.TryRecoverDltVariables("Unknown", "no digits here"));
        Assert.False(TransactionalSmsTemplates.ContainsPromotionalCopy(" "));
        Assert.True(TransactionalSmsTemplates.ContainsPromotionalCopy("Win a free gift offer today"));
    }

    private sealed class FixedMonitor<T> : IOptionsMonitor<T>
        where T : class
    {
        public FixedMonitor(T value) => CurrentValue = value;

        public T CurrentValue { get; }

        public T Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
    }
}
