using SmartPackageHub.Domains.Abstractions.Guards;
using SmartPackageHub.Domains.Abstractions.ValueObjects;

namespace SmartPackageHub.Domains.UnitTests;

public sealed class GuardAndValueObjectTests
{
    [Fact]
    public void Guard_NullOrEmpty_ReturnsValue()
    {
        Assert.Equal("SPH", Guard.Against.NullOrEmpty("SPH"));
    }

    [Fact]
    public void Guard_NullOrEmpty_ThrowsForMissingValue()
    {
        Assert.Throws<DomainException>(() => Guard.Against.NullOrEmpty(string.Empty));
    }

    [Fact]
    public void ValueObject_Equals_UsesEqualityComponents()
    {
        var left = new SampleValue("Tower-A");
        var right = new SampleValue("Tower-A");
        var other = new SampleValue("Tower-B");

        Assert.Equal(left, right);
        Assert.NotEqual(left, other);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    private sealed class SampleValue : ValueObject
    {
        private readonly string _value;

        public SampleValue(string value) => _value = value;

        protected override IEnumerable<object> GetEqualityComponents()
        {
            yield return _value;
        }
    }
}
