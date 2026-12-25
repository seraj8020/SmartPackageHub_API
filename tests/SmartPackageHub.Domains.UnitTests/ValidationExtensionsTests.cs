using System.ComponentModel.DataAnnotations;
using SmartPackageHub.Domains.Extensions;

namespace SmartPackageHub.Domains.UnitTests;

public sealed class ValidationExtensionsTests
{
    [Fact]
    public void NotBeEmpty_AcceptsValuesAndRejectsBlanks()
    {
        Assert.Equal("intake", "intake".NotBeEmpty());
        Assert.Throws<ValidationException>(() => string.Empty.NotBeEmpty());
        Assert.Throws<ValidationException>(() => ((string?)null).NotBeEmptyOrNull());
    }

    [Fact]
    public void NotBeEmpty_RejectsEmptyGuidAndDefaultDate()
    {
        var id = Guid.NewGuid();
        Assert.Equal(id, id.NotBeEmpty());
        Assert.Throws<ValidationException>(() => Guid.Empty.NotBeEmpty());
        Assert.Throws<ValidationException>(() => DateTime.MinValue.NotBeEmpty());
        DateTime.UtcNow.NotBeEmpty();
    }

    [Fact]
    public void ContactAndNumberGuards_AcceptValidValues()
    {
        Assert.Equal("ops@example.com", "ops@example.com".NotBeInvalidEmail());
        Assert.Equal("9876543210", "9876543210".NotBeInvalidMobileNumber());
        Assert.Equal("USD", "usd".NotBeInvalidCurrency());
        Assert.Equal(4, 4.NotBeNegativeOrZero());
        Assert.Equal(3m, 3m.NotBeNegative());
        Assert.Equal("A-101", " A-101 ".NotBeNullOrWhiteSpace().Trim());
        Assert.Throws<ValidationException>(() => "bad".NotBeInvalidEmail());
        Assert.Throws<ValidationException>(() => 0.NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => "GBP".NotBeInvalidCurrency());
        Assert.Equal("+91-9876543210", "+91-9876543210".NotBeInvalidPhoneNumber());
        Assert.Equal(5L, ((long?)5).NotBeNegativeOrZero());
        Assert.Equal(2.5, 2.5.NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => ((Guid?)null).NotBeEmpty());
        Assert.Throws<ValidationException>(() => " ".NotBeNullOrWhiteSpace());
    }

    [Fact]
    public void NotBeNull_ReturnsValueOrThrows()
    {
        Assert.Equal("shelf", "shelf".NotBeNull());
        Assert.Throws<ValidationException>(() => ((string?)null).NotBeNull());
    }
}
