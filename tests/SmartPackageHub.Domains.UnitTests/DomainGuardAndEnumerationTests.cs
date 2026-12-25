using System.ComponentModel;
using SmartPackageHub.Domains.Abstractions.Entities;
using SmartPackageHub.Domains.Abstractions.Guards;
using SmartPackageHub.Domains.Extensions;

namespace SmartPackageHub.Domains.UnitTests;

public sealed class DomainGuardAndEnumerationTests
{
    [Fact]
    public void Enumeration_ParsesComparesAndRejectsUnknownValues()
    {
        var all = Enumeration.GetAll<SampleStatus>().ToList();

        Assert.Equal(2, all.Count);
        Assert.Equal(SampleStatus.Open, Enumeration.FromValue<SampleStatus>(1));
        Assert.Equal(SampleStatus.Closed, Enumeration.FromDisplayName<SampleStatus>("Closed"));
        Assert.True(SampleStatus.Open < SampleStatus.Closed);
        Assert.True(SampleStatus.Closed > SampleStatus.Open);
        Assert.True(SampleStatus.Open <= SampleStatus.Closed);
        Assert.True(SampleStatus.Closed >= SampleStatus.Open);
        Assert.True(SampleStatus.Open != SampleStatus.Closed);
        Assert.Equal(0, SampleStatus.Open.CompareTo(SampleStatus.Open));
        Assert.Equal(1, Enumeration.AbsoluteDifference(SampleStatus.Open, SampleStatus.Closed));
        Assert.Equal("Open", SampleStatus.Open.ToString());
        Assert.Throws<InvalidOperationException>(() => Enumeration.FromValue<SampleStatus>(9));
    }

    [Fact]
    public void GuardsAndEnumDescription_RejectMissingValues()
    {
        Assert.Equal("hub", Guard.Against.NullOrEmpty("hub"));
        Assert.Throws<DomainException>(() => Guard.Against.NullOrEmpty(""));
        Guard.Against.LessThan(5, 1);
        Guard.Against.ValueOutOfRange(5, 1, 10);
        Assert.Equal("shelf", Guard.Against.NotFound("shelf"));
        Assert.Throws<DomainException>(() => Guard.Against.LessThan(0, 1));
        Assert.Throws<NotFoundException>(() => Guard.Against.NotFound<string>(null));
        Assert.Equal("Ready", SampleLabel.Ready.GetDescription());
        Assert.Equal(string.Empty, SampleLabel.Plain.GetDescription());

        var business = new BusinessRuleException("blocked", new InvalidOperationException("inner"));
        var missing = new NotFoundException("missing");
        var bad = new BadRequestException("bad");
        var custom = new CustomException("custom");

        Assert.Equal("blocked", business.Message);
        Assert.Equal("missing", missing.Message);
        Assert.Equal("bad", bad.Message);
        Assert.Equal("custom", custom.Message);
    }

    private sealed class SampleStatus : Enumeration
    {
        public static readonly SampleStatus Open = new(1, "Open");
        public static readonly SampleStatus Closed = new(2, "Closed");

        private SampleStatus(int id, string name)
            : base(id, name)
        {
        }
    }

    private enum SampleLabel
    {
        [Description("Ready")]
        Ready,
        Plain,
    }
}
