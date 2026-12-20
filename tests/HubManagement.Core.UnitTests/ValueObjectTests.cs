using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.ValueObjects;

namespace HubManagement.Core.UnitTests;

public sealed class ValueObjectTests
{
    [Fact]
    public void TrackingNumber_Create_RejectsShortValue()
    {
        var error = Assert.Throws<ArgumentException>(() => TrackingNumber.Create("ABC"));
        Assert.Equal("value", error.ParamName);
    }

    [Fact]
    public void UnitNumber_Create_TrimsAndIgnoresCaseForEquality()
    {
        var left = UnitNumber.Create(" 12B ");
        var right = UnitNumber.Create("12b");

        Assert.Equal("12B", left.Value);
        Assert.Equal(left, right);
    }

    [Fact]
    public void Resident_Create_RequiresFlatNumber()
    {
        var error = Assert.Throws<ArgumentException>(() => Resident.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Asha Rao",
            "9876543210",
            "A",
            " ",
            isMember: true,
            picUrl: null,
            isActive: true));

        Assert.Equal("unitNumber", error.ParamName);
    }
}
