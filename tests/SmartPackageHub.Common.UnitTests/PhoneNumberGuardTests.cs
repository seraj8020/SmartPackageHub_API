using SmartPackageHub.Common.Services.Messaging.Guards;

namespace SmartPackageHub.Common.UnitTests;

public sealed class PhoneNumberGuardTests
{
    [Theory]
    [InlineData("9876543210", "9876543210")]
    [InlineData("+91 98765 43210", "9876543210")]
    [InlineData("09876543210", "9876543210")]
    public void TryNormalizeIndiaMobile_AcceptsValidNumbers(string raw, string expected)
    {
        var ok = PhoneNumberGuard.TryNormalizeIndiaMobile(raw, out var local);

        Assert.True(ok);
        Assert.Equal(expected, local);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("5876543210")]
    public void TryNormalizeIndiaMobile_RejectsInvalidNumbers(string? raw)
    {
        Assert.False(PhoneNumberGuard.TryNormalizeIndiaMobile(raw, out _));
    }
}
