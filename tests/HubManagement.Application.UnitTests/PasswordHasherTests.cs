using HubManagement.Application.Auth.Services;

namespace HubManagement.Application.UnitTests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void Hash_ThenVerify_AcceptsOriginalPassword()
    {
        var hash = PasswordHasher.Hash("Staff@123");

        Assert.True(PasswordHasher.Verify("Staff@123", hash));
    }

    [Fact]
    public void Verify_RejectsWrongPassword()
    {
        var hash = PasswordHasher.Hash("Staff@123");

        Assert.False(PasswordHasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void Verify_RejectsMalformedHash()
    {
        Assert.False(PasswordHasher.Verify("Staff@123", "not-a-valid-hash"));
    }
}
