using SmartPackageHub.Common.Services.FeatureFlags.Services;
using SmartPackageHub.Common.Services.Messaging.Encoding;
using SmartPackageHub.Common.Services.Storage.Services;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.Common.UnitTests;

public sealed class SmsAndPhotoPathTests
{
    [Fact]
    public void SmsEncodingHelper_DetectsGsm7AndRewritesUnsafeCharacters()
    {
        Assert.True(SmsEncodingHelper.IsGsm7Compatible("OTP 123456"));
        Assert.False(SmsEncodingHelper.IsGsm7Compatible("OTP – 123"));
        Assert.Equal("OTP - 123", SmsEncodingHelper.ToGsm7SafeOtpMessage("OTP – 123"));
        Assert.Equal(1, SmsEncodingHelper.EstimateSegmentCount("OTP 123456"));
        Assert.Equal(2, SmsEncodingHelper.EstimateSegmentCount(new string('A', 161)));
        Assert.Equal(2, SmsEncodingHelper.EstimateSegmentCount(new string('अ', 71)));
        Assert.Contains("?", SmsEncodingHelper.ToGsm7SafeOtpMessage("OTP अ"), StringComparison.Ordinal);
    }

    [Fact]
    public void PhotoStoragePaths_BuildsArrivalAndDamageKeys()
    {
        Assert.Equal("arrival/photo-1.jpg", PhotoStoragePaths.ArrivalBlob("photo-1"));
        Assert.Equal("arrival/photo-1.jpg.meta.json", PhotoStoragePaths.ArrivalMeta("photo-1"));
        Assert.Equal("arrival/photo-1.link", PhotoStoragePaths.ArrivalLink("photo-1"));
        Assert.Equal("parcel-blobs/photo-1.jpg", PhotoStoragePaths.LegacyArrivalBlob("photo-1"));
        Assert.StartsWith("damage/", PhotoStoragePaths.DamageBlob(Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")), StringComparison.Ordinal);
    }

    [Fact]
    public void FeatureFlagsService_ReadsConfiguredFlags()
    {
        var options = new Mock<IOptionsMonitor<FeatureFlagsOptions>>();
        options.SetupGet(monitor => monitor.CurrentValue).Returns(new FeatureFlagsOptions
        {
            CashOnDelivery = true,
            SmsOtp = false,
        });
        var flags = new FeatureFlagsService(options.Object);

        Assert.True(flags.IsEnabled("COD"));
        Assert.False(flags.IsEnabled("SMSOTP"));
        Assert.False(flags.IsEnabled("unknown"));
    }
}
