using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging.Abstractions;
using SmartPackageHub.Domains.Abstractions.Entities;
using SmartPackageHub.Domains.Abstractions.Guards;
using SmartPackageHub.Domains.Extensions;

namespace SmartPackageHub.Domains.UnitTests;

public sealed class DomainRemainingCoverageTests
{
    [Fact]
    public void EnumerationEntityAndGuards_CoverNullAndEmptyBranches()
    {
        Assert.True(SampleStatus.Open < SampleStatus.Closed);
        Assert.False(SampleStatus.Open == null);
        Assert.True(SampleStatus.Open != null);
        Assert.False(SampleStatus.Open < null);
        Assert.False(SampleStatus.Open <= null);
        Assert.False(SampleStatus.Open > null);
        Assert.False(SampleStatus.Open >= null);
        Assert.False(SampleStatus.Open.Equals(null));
        Assert.False(SampleStatus.Open.Equals("Open"));
        Assert.Equal(SampleStatus.Open.Id.GetHashCode(), SampleStatus.Open.GetHashCode());
        Assert.Throws<ArgumentNullException>(() => SampleStatus.Open.CompareTo(null));
        Assert.Throws<ArgumentNullException>(() => Enumeration.AbsoluteDifference(null!, SampleStatus.Open));
        Assert.Throws<InvalidOperationException>(() => Enumeration.FromDisplayName<SampleStatus>("Missing"));

        var entity = new SampleEntity();
        var created = new SampleEntity(Guid.NewGuid());
        entity.AddDomainEvent(new SmartPackageHub.Domains.Abstractions.DomainEvents.DomainEvent());
        Assert.Single(entity.DomainEvents);
        entity.ClearDomainEvents();
        Assert.Empty(entity.DomainEvents);
        Assert.NotEqual(Guid.Empty, created.Id);

        GuardClauseExtensions.SetLogger(NullLogger.Instance);
        Assert.Throws<ArgumentNullException>(() => GuardClauseExtensions.SetLogger(null!));
        Assert.Throws<DomainException>(() => Guard.Against.NullOrEmpty(""));
        Assert.Throws<NotFoundException>(() => Guard.Against.NotFound<string>(null));
        Assert.Throws<DomainException>(() => Guard.Against.ValueOutOfRange(0, 1, 3));

        Assert.Equal("Bad request", new BadRequestException().Message);
        Assert.Equal("Bad request", new BadRequestException("Bad request", new InvalidOperationException("inner")).Message);
        Assert.Equal("An error occurred.", new CustomException().Message);
        Assert.Equal("custom", new CustomException("custom").Message);
        Assert.Equal("custom", new CustomException("custom", new InvalidOperationException("inner")).Message);
        Assert.Contains("CustomException", new CustomException("custom").ToString(), StringComparison.Ordinal);

        Assert.Throws<ArgumentNullException>(() => ((Enum)null!).GetDescription());
        Assert.Equal("Ready", SampleLabel.Ready.GetDescription());
    }

    [Fact]
    public void ValidationExtensions_CoverRemainingOverloads()
    {
        Assert.Equal("hub", "hub".NotBeEmpty());
        Assert.Throws<ArgumentNullException>(() => ((string)null!).NotBeEmpty());
        Assert.Throws<ValidationException>(() => string.Empty.NotBeEmpty());
        Guid? empty = Guid.Empty;
        Assert.Throws<ValidationException>(() => empty.NotBeEmpty());
        Guid? present = Guid.NewGuid();
        Assert.Equal(present, present.NotBeEmpty());
        Assert.Throws<ValidationException>(() => ((string?)null).NotBeEmptyOrNull());
        Assert.Throws<ValidationException>(() => ((RoleKind)99).NotBeEmpty());
        long? missingLong = null;
        Assert.Throws<ValidationException>(() => missingLong.NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => ((long?)0).NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => ((int?)0).NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => ((decimal?)0).NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => ((double?)0).NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => (-1L).NotBeNegativeOrZero());
        Assert.Throws<ValidationException>(() => (-1m).NotBeNegative());
        Assert.Equal(0m, 0m.NotBeNegative());
        Assert.Throws<ValidationException>(() => " ".NotBeInvalidEmail());
        Assert.Throws<ArgumentNullException>(() => ((string)null!).NotBeInvalidPhoneNumber());
        Assert.Throws<ArgumentNullException>(() => ((string)null!).NotBeInvalidMobileNumber());
        Assert.Throws<ArgumentNullException>(() => ((string)null!).NotBeInvalidCurrency());
        Assert.Equal("kept", "kept".NotBeNull(new InvalidOperationException("missing")));
        DateTime.UtcNow.NotBeEmpty();
    }

    private sealed class SampleEntity : EntityBase
    {
        public SampleEntity()
        {
        }

        public SampleEntity(Guid id)
            : base(id)
        {
        }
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
        [System.ComponentModel.Description("Ready")]
        Ready,
    }

    private enum RoleKind
    {
        Staff,
    }
}
