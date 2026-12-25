using SmartPackageHub.Common.Services.Messaging;

namespace SmartPackageHub.Common.UnitTests;

public sealed class TransactionalSmsTemplateTests
{
    [Fact]
    public void Templates_IncludeOtpAndRejectPromotionalCopy()
    {
        var login = TransactionalSmsTemplates.LoginOtp("123456", 10);
        var pickup = TransactionalSmsTemplates.PickupOtp("654321", "DL12345678", "7 days");

        Assert.Contains("123456", login.Body, StringComparison.Ordinal);
        Assert.Contains("654321", pickup.Body, StringComparison.Ordinal);
        Assert.False(TransactionalSmsTemplates.ContainsPromotionalCopy(login.Body));
        Assert.False(string.IsNullOrWhiteSpace(TransactionalSmsTemplates.ResolveDltTemplateKey(login.TemplateKey)));
        Assert.Equal("ParcelReady", TransactionalSmsTemplates.ResolveDltTemplateKey("IntakeReceived"));
        Assert.Equal(string.Empty, TransactionalSmsTemplates.ResolveDltTemplateKey("Unknown"));
    }

    [Fact]
    public void Templates_BuildParcelReadyAndRecoverVariables()
    {
        var ready = TransactionalSmsTemplates.ParcelReady("Delhivery", "DL12345678", "101", "A-01-1", "654321");
        var alert = TransactionalSmsTemplates.ServiceAlert("Package waiting at the hub", "DL12345678");

        Assert.Contains("654321", ready.Body, StringComparison.Ordinal);
        Assert.False(TransactionalSmsTemplates.ContainsPromotionalCopy(alert.Body));
        Assert.True(TransactionalSmsTemplates.ContainsPromotionalCopy("Buy now and get 10% off"));
        Assert.False(string.IsNullOrWhiteSpace(TransactionalSmsTemplates.TryRecoverDltVariables("LoginOtp", TransactionalSmsTemplates.LoginOtp("123456", 10).Body)));
        Assert.False(string.IsNullOrWhiteSpace(TransactionalSmsTemplates.TryRecoverDltVariables("PickupOtp", TransactionalSmsTemplates.PickupOtp("654321", "DL12345678", "7 days").Body)));
        Assert.False(string.IsNullOrWhiteSpace(TransactionalSmsTemplates.TryRecoverDltVariables("ParcelReady", alert.Body)));
    }
}
