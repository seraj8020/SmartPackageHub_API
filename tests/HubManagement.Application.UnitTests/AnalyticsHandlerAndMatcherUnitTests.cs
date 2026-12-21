using AutoMapper;
using HubManagement.Application.Analytics.Queries;
using HubManagement.Application.HubUsers.Queries;
using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Moq;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class AnalyticsHandlerAndMatcherUnitTests
{
    [Fact]
    public async Task MetricPackages_ReturnsReceivedDeliveredAndPendingRows()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var society = CreateSociety("Metric Society");
        var receivedAt = DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(8, 0)), DateTimeKind.Utc);
        var open = CreatePackage(society.Id, Guid.NewGuid(), PackageStatus.Shelved, receivedAt);
        var delivered = CreatePackage(society.Id, Guid.NewGuid(), PackageStatus.Delivered, receivedAt.AddHours(1));
        var delivery = Delivery.Create(society.Id, delivered.Id, Guid.NewGuid(), delivered.ResidentId!.Value, null, null, "CounterPickup", receivedAt.AddHours(3), "done");
        delivery.CompleteDelivery();

        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(open);
        packages.Seed(delivered);
        var deliveries = new InMemoryRepository<Delivery>();
        deliveries.Seed(delivery);
        var analytics = new InMemoryRepository<AnalyticsDaily>();
        analytics.Seed(AnalyticsDaily.Create(society.Id, day, 2, 1, 0, receivedAt.AddHours(6), pendingCountVersion: 1));

        var handler = new GetDashboardMetricPackagesQueryHandler(Mock.Of<IMapper>(), packages, deliveries, societies, analytics);

        var received = await handler.Handle(new GetDashboardMetricPackagesQuery(society.Id, day, "received"), CancellationToken.None);
        var deliveredPage = await handler.Handle(new GetDashboardMetricPackagesQuery(society.Id, day, "DELIVERED", 1, 10), CancellationToken.None);
        var pending = await handler.Handle(new GetDashboardMetricPackagesQuery(society.Id, day, "pending"), CancellationToken.None);

        Assert.Equal(2, received.TotalCount);
        Assert.Equal(1, deliveredPage.TotalCount);
        Assert.True(pending.TotalCount >= 1);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.Handle(new GetDashboardMetricPackagesQuery(society.Id, day, "unknown"), CancellationToken.None));
    }

    [Fact]
    public async Task RecentActivityAndAuditExport_CoverDayHopsAndSearchFilters()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var society = CreateSociety("Activity Society");
        society.MarkOnboarded(DateTime.UtcNow);
        var residentId = Guid.NewGuid();
        var shelf = Shelf.Create(society.Id, "A-01-1", "A", false, 10, ShelfLocation.Create("A", "01", 1));
        var receivedAt = DateTime.UtcNow.AddHours(-2);
        var legacy = CreatePackage(society.Id, residentId, PackageStatus.Received, receivedAt);
        legacy.AssignShelf(shelf.Id);
        legacy.ShelfPackage();
        var delivered = CreatePackage(society.Id, residentId, PackageStatus.Delivered, receivedAt.AddMinutes(5));
        var delivery = Delivery.Create(society.Id, delivered.Id, Guid.NewGuid(), residentId, Guid.NewGuid(), null, "DoorDelivery", DateTime.UtcNow.AddHours(-1), "done");
        delivery.CompleteDelivery();
        var hopped = CreatePackage(society.Id, residentId, PackageStatus.Received, receivedAt.AddMinutes(10));
        var hop = PackageCustodyHop.Create(hopped.Id, society.Id, "Received", DateTime.UtcNow.AddMinutes(-30), staffUsername: "staff");

        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(legacy);
        packages.Seed(delivered);
        packages.Seed(hopped);
        var deliveries = new InMemoryRepository<Delivery>();
        deliveries.Seed(delivery);
        var hops = new InMemoryRepository<PackageCustodyHop>();
        hops.Seed(hop);
        var shelves = new InMemoryRepository<Shelf>();
        shelves.Seed(shelf);

        var activity = new GetRecentActivityQueryHandler(Mock.Of<IMapper>(), societies, packages, deliveries, hops, shelves);
        var rolling = await activity.Handle(new GetRecentActivityQuery(society.Id, 20), CancellationToken.None);
        var dayFeed = await activity.Handle(new GetRecentActivityQuery(society.Id, 5, day), CancellationToken.None);
        Assert.NotEmpty(rolling);
        Assert.NotEmpty(dayFeed);

        var export = new ExportAuditTrailQueryHandler(Mock.Of<IMapper>(), packages, societies, deliveries, hops);
        var csv = await export.Handle(
            new ExportAuditTrailQuery(society.Id, "Priya", "Delhivery", day.AddDays(-1), day, hopped.Id),
            CancellationToken.None);
        Assert.Contains("packageNumber", csv.CsvContent, StringComparison.Ordinal);
        Assert.Contains(hopped.PkgNumber, csv.CsvContent, StringComparison.Ordinal);

        var search = new SearchAuditPackagesQueryHandler(Mock.Of<IMapper>(), packages, societies, deliveries);
        var page = await search.Handle(
            new SearchAuditPackagesQuery(society.Id, delivered.CourierAwb, "Delhivery", day.AddDays(-1), day, 1, 10),
            CancellationToken.None);
        Assert.True(page.TotalCount >= 1);
    }

    [Fact]
    public async Task GetUsers_ProjectsSocietyLinks()
    {
        var society = CreateSociety("Users Society");
        var user = User.Create("desk.staff", ContactInfo.Create("desk@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500022");
        var users = new InMemoryRepository<User>();
        users.Seed(user);
        var links = new InMemoryRepository<UserSociety>();
        links.Seed(UserSociety.Create(user.Id, society.Id));
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);

        var handler = new GetUsersQueryHandler(Mock.Of<IMapper>(), users, links, societies);
        var rows = await handler.Handle(new GetUsersQuery(), CancellationToken.None);

        var row = Assert.Single(rows);
        Assert.Contains(society.Id, row.SocietyIds);
        Assert.Contains(society.Name, row.SocietyNames);
    }

    [Fact]
    public void ResidentMatcher_CoversFuzzyTowerFlatAndEmptySearch()
    {
        var active = Resident.Create(Guid.NewGuid(), Guid.NewGuid(), "Rehan Khan", "9876543210", "3T", "101", true, new Uri("https://cdn.example.com/a.png"), true);
        var inactive = Resident.Create(active.SocietyId, Guid.NewGuid(), "Other Person", "9876543211", "Tower B", "Flat 202", false, (Uri?)null, true);

        Assert.False(ResidentMatcher.TowerEquals(null, "A"));
        Assert.True(ResidentMatcher.TowerEquals("3T", "3"));
        Assert.True(ResidentMatcher.TowerEquals("Tower A", "A"));
        Assert.False(ResidentMatcher.FlatEquals("101", " "));
        Assert.True(ResidentMatcher.FlatEquals("Flat 101", "101"));
        Assert.Equal(2, ResidentMatcher.Search([active, inactive], null).Count);
        Assert.Single(ResidentMatcher.Search([active, inactive], "3T-101"));
        Assert.Single(ResidentMatcher.FuzzyByName([active, inactive], "RehanKhn"));
        Assert.Empty(ResidentMatcher.FuzzyByName([active], "ab"));
        Assert.Empty(ResidentMatcher.FuzzyByName([active], " "));
        Assert.Contains("cdn.example.com", ResidentMatcher.ToDto(active).AvatarUrl!.Host, StringComparison.Ordinal);
        Assert.Equal("Tower B-Flat 202", ResidentMatcher.ToDto(inactive).Unit);
    }

    [Theory]
    [InlineData("Amazon TBA123456789012 Tower B Flat 202 Deliver to Asha Rao", "Amazon", "B", "202")]
    [InlineData("Blue Dart AWB BD1234567890 flat 303 tower C", "BlueDart", "C", "303")]
    [InlineData("Ekart FMPP1234567890 Tower 3T Flat 110", "Flipkart", "3T", "110")]
    [InlineData("DTDC tracking DL9988776655", "DTDC", null, null)]
    public void LabelTextParser_ReadsCourierLayouts(string text, string courier, string? tower, string? flat)
    {
        var parsed = LabelTextParser.Parse(text);
        Assert.Equal(courier, parsed.Courier);
        if (tower is not null)
            Assert.Equal(tower, parsed.Tower);
        if (flat is not null)
            Assert.Equal(flat, parsed.FlatNumber);
    }

    private static Society CreateSociety(string name) =>
        Society.Create(
            name,
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.com",
            "9800000004");

    private static Package CreatePackage(Guid societyId, Guid? residentId, PackageStatus status, DateTime receivedAt) =>
        Package.Create(
            societyId,
            residentId,
            null,
            Guid.NewGuid(),
            "SPH" + Guid.NewGuid().ToString("N")[..10],
            PackageDimensions.Create(1, 1, 1, 1),
            "Delhivery",
            "DL" + Guid.NewGuid().ToString("N")[..10],
            "Priya Sharma",
            "A",
            "101",
            status,
            receivedAt);
}
