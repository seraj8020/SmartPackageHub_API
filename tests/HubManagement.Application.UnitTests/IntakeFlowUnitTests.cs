using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Application.Scans.Helpers;
using HubManagement.Application.Societies.Commands;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class IntakeFlowUnitTests
{
    [Theory]
    [InlineData(null, "Tracking number is required")]
    [InlineData("SHORT", "Tracking number must be at least 8 characters")]
    [InlineData("DL1234567890", null)]
    public void ValidateTracking_EnforcesLength(string? awb, string? expected)
    {
        Assert.Equal(expected, HubPackageFactory.ValidateTracking(awb, 40));
    }

    [Fact]
    public void ParseLabel_ReadsCourierTowerFlatAndTracking()
    {
        var parsed = LabelTextParser.Parse(
            "Delhivery AWB DL1234567890 Tower A Flat 101 Deliver to Priya Sharma");

        Assert.Equal("Delhivery", parsed.Courier);
        Assert.Equal("A", parsed.Tower);
        Assert.Equal("101", parsed.FlatNumber);
        Assert.Equal("DL1234567890", parsed.Awb);
        Assert.Contains("Priya", parsed.RecipientName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParseLabel_ReturnsEmptyFieldsForBlankText()
    {
        var parsed = LabelTextParser.Parse(" ");

        Assert.True(string.IsNullOrWhiteSpace(parsed.Awb));
        Assert.True(string.IsNullOrWhiteSpace(parsed.Courier));
    }

    [Fact]
    public void ShelfCode_BuildsFromZoneAisleAndTierWhenCodeMissing()
    {
        var code = ShelfCommandHelper.ResolveSlotCode("", "A", "01", 1, "A");

        Assert.False(string.IsNullOrWhiteSpace(code));
        Assert.Null(ShelfCommandHelper.ValidateFields(code, "A", 1));
    }

    [Fact]
    public void ShelfCode_RejectsMissingTower()
    {
        var error = ShelfCommandHelper.ValidateFields("A-01-1", " ", 1);

        Assert.Equal("Tower / wing is required.", error);
    }

    [Fact]
    public void IntakeText_CleansAndTruncates()
    {
        Assert.Null(IntakeText.Clean("  ", 10));
        Assert.Equal("DL123", IntakeText.Clean(" DL123 ", 10));
        Assert.Equal("DL12345678", IntakeText.First("DL12345678", "OTHER"));
    }

    [Fact]
    public void ResidentMatcher_MatchesTowerFlatAndSearchText()
    {
        var resident = Resident.Create(Guid.NewGuid(), Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);

        Assert.True(ResidentMatcher.TowerEquals("Tower A", "A"));
        Assert.True(ResidentMatcher.FlatEquals("101", "101"));
        Assert.Single(ResidentMatcher.ByTowerAndFlat([resident], "A", "101"));
        Assert.Single(ResidentMatcher.Search([resident], "Priya"));
        Assert.Equal("A-101", ResidentMatcher.ToDto(resident).Unit);
    }

    [Fact]
    public void SupportSlaPolicy_UsesPriorityAndRightsMarkers()
    {
        Assert.True(SupportSlaPolicy.IsRightsTicket("Privacy", "Need a copy"));
        Assert.False(SupportSlaPolicy.IsRightsTicket("Delivery", "Package missing"));
        Assert.Equal(4, SupportSlaPolicy.FirstResponseBusinessHours("P1"));
        Assert.True(SupportSlaPolicy.ResolutionBusinessHours("P3") > SupportSlaPolicy.ResolutionBusinessHours("P2"));
        Assert.Equal(9, SupportSlaPolicy.FirstResponseBusinessHours("P2"));
        Assert.Equal(27, SupportSlaPolicy.ResolutionBusinessHours("P2"));
    }

    [Fact]
    public void SupportSlaClock_AdvancesAcrossBusinessHours()
    {
        var mondayMorningUtc = new DateTime(2026, 12, 21, 4, 30, 0, DateTimeKind.Utc);
        var due = SupportSlaClock.AddBusinessHours(mondayMorningUtc, 2, "Asia/Kolkata");

        Assert.True(due > mondayMorningUtc);
        Assert.Equal(mondayMorningUtc, SupportSlaClock.AddBusinessHours(mondayMorningUtc, 0, "Asia/Kolkata"));
        Assert.Throws<ArgumentOutOfRangeException>(() => SupportSlaClock.AddBusinessHours(mondayMorningUtc, -1, "UTC"));
        Assert.False(string.IsNullOrWhiteSpace(SupportSlaClock.ResolveTimeZone("not-a-zone").Id));
        Assert.True(SupportSlaClock.AddBusinessDays(mondayMorningUtc, 1, "India Standard Time") > mondayMorningUtc);
    }

    [Fact]
    public void LabelAndScanParsers_CleanTowerFlatAndTracking()
    {
        Assert.Equal("A", LabelTextParser.CleanTower("Tower A"));
        Assert.Equal("101", LabelTextParser.CleanFlat("Flat 101"));
        Assert.Equal("DL12345678", ScanCodeParser.ParseTracking("Delhivery", "DL12345678"));
        Assert.Equal("TBA123456", ScanCodeParser.ParseTracking("amazon", "code TBA123456 extra"));
    }

    [Fact]
    public void FaqArticleMapper_FiltersPublishedSearchText()
    {
        var article = FaqArticle.Create("Pickup", "How do I collect a parcel?", "Show the pickup OTP at the hub.", 1);

        Assert.True(FaqArticleMapper.MatchesSearch(article, "otp"));
        Assert.False(FaqArticleMapper.MatchesSearch(article, "invoice"));
        Assert.Single(FaqArticleMapper.MapOrdered([article]));
    }

    [Fact]
    public void ErasureApprovalPolicy_RequiresSocietyApprovalForActiveMembers()
    {
        var society = Society.Create(
            "Intake Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.test",
            "9800000001");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);

        var decision = ErasureApprovalPolicy.Evaluate(resident, society, "Resident");

        Assert.True(decision.RequiresSocietyApproval);
    }
}
