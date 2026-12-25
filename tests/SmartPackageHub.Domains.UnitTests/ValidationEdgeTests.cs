using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging.Abstractions;
using SmartPackageHub.Domains.Abstractions.Guards;
using SmartPackageHub.Domains.Extensions;

namespace SmartPackageHub.Domains.UnitTests;

public sealed class ValidationEdgeTests
{
    [Fact]
    public void ValidationExtensions_CoverNumericEmailPhoneAndCurrencyBranches()
    {
        Assert.Equal(4, 4.NotBeNegativeOrZero());
        Assert.Equal(4L, 4L.NotBeNegativeOrZero());
        Assert.Equal(4L, ((long?)4).NotBeNegativeOrZero());
        Assert.Equal(4, ((int?)4).NotBeNegativeOrZero());
        Assert.Equal(1.5m, 1.5m.NotBeNegativeOrZero());
        Assert.Equal(1.5m, ((decimal?)1.5m).NotBeNegativeOrZero());
        Assert.Equal(1.5d, 1.5d.NotBeNegativeOrZero());
        Assert.Equal(1.5d, ((double?)1.5d).NotBeNegativeOrZero());
        Assert.Equal(0m, 0m.NotBeNegative());
        Assert.Equal("user@example.com", "user@example.com".NotBeInvalidEmail());
        Assert.Equal("+91-9876543210", "+91-9876543210".NotBeInvalidPhoneNumber());
        Assert.Equal("9876543210", "9876543210".NotBeInvalidMobileNumber());
        Assert.Equal("USD", "USD".NotBeInvalidCurrency());
        Assert.Equal("kept", "kept".NotBeNullOrWhiteSpace());
        Assert.Equal(RoleKind.Staff, RoleKind.Staff.NotBeEmpty());
        Assert.Throws<ValidationException>(() => 0.NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => (-1m).NotBeNegative());
        Assert.Throws<ValidationException>(() => "bad".NotBeInvalidEmail());
        Assert.Throws<ValidationException>(() => "12".NotBeInvalidPhoneNumber());
        Assert.Throws<ValidationException>(() => "123".NotBeInvalidMobileNumber());
        Assert.Throws<ValidationException>(() => "INR".NotBeInvalidCurrency());
        Assert.Throws<ValidationException>(() => " ".NotBeNullOrWhiteSpace());
        Assert.Throws<ValidationException>(() => ((string?)null).NotBeNull());
        Assert.Throws<InvalidOperationException>(() => ((string?)null).NotBeNull(new InvalidOperationException("missing")));
        Assert.Equal(3, new NotNegativeOrZero(3).Value);
    }

    [Fact]
    public void Guard_UsesConfiguredLoggerForFailures()
    {
        GuardClauseExtensions.SetLogger(NullLogger.Instance);
        Assert.Throws<DomainException>(() => Guard.Against.NullOrEmpty(string.Empty, "name"));
        Assert.Throws<NotFoundException>(() => Guard.Against.NotFound<string>(null));
        Guard.Against.LessThan(2, 1, "amount");
        Guard.Against.ValueOutOfRange(2, 1, 3, "amount");
        Assert.Throws<DomainException>(() => Guard.Against.LessThan(0, 1, "amount"));
        Assert.Throws<DomainException>(() => Guard.Against.ValueOutOfRange(9, 1, 3, "amount"));
    }

    private enum RoleKind
    {
        Staff = 1,
    }
}
