using AutoMapper;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Queries;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartPackageHub.Common.Services.Storage.Abstractions;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class ResidentPackageOverdueTests
{
    [Fact]
    public void Evaluate_MarksShelvedPackageOverdueAfterConfiguredThresholdFromShelfTime()
    {
        var now = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
        var received = now.AddHours(-40);
        var shelved = now.AddHours(-25);

        var overdue = ResidentPackageOverdue.Evaluate(
            PackageStatus.Shelved,
            received,
            shelved,
            24,
            now);

        Assert.True(overdue.IsOverdue);
        Assert.Equal(25, overdue.HeldHours);
        Assert.Equal(1, overdue.OverdueDays);
    }

    [Fact]
    public void Evaluate_DoesNotMarkPackageBeforeThresholdOrAfterItLeavesWaiting()
    {
        var now = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
        var shelved = now.AddHours(-10);

        var fresh = ResidentPackageOverdue.Evaluate(PackageStatus.Shelved, shelved, shelved, 24, now);
        var dispatched = ResidentPackageOverdue.Evaluate(PackageStatus.Dispatched, shelved.AddHours(-30), shelved, 24, now);
        var delivered = ResidentPackageOverdue.Evaluate(PackageStatus.Delivered, shelved.AddHours(-30), shelved, 24, now);
        var received = ResidentPackageOverdue.Evaluate(PackageStatus.Received, now.AddHours(-40), null, 24, now);
        var returned = ResidentPackageOverdue.Evaluate(PackageStatus.ReturnClosed, shelved.AddHours(-30), shelved, 24, now);

        Assert.False(fresh.IsOverdue);
        Assert.False(dispatched.IsOverdue);
        Assert.False(delivered.IsOverdue);
        Assert.False(received.IsOverdue);
        Assert.False(returned.IsOverdue);
    }

    [Fact]
    public void Evaluate_UsesSocietyThresholdInsteadOfHardcodedTwentyFourHours()
    {
        var now = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
        var shelved = now.AddHours(-30);

        var stillWaiting = ResidentPackageOverdue.Evaluate(PackageStatus.Shelved, shelved, shelved, 36, now);
        var overdue = ResidentPackageOverdue.Evaluate(PackageStatus.Shelved, shelved, shelved, 24, now);

        Assert.False(stillWaiting.IsOverdue);
        Assert.True(overdue.IsOverdue);
    }

    [Fact]
    public async Task ResidentInboxAndDetail_ExposeOverdueOnlyWhileShelvedPastThreshold()
    {
        var society = Society.Create(
            "Overdue Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "ops@example.com",
            "9800000001");
        society.ConfigureOverdueAndReminderPolicies(36, new TimeOnly(10, 0), "Asia/Kolkata");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);

        var overdue = CreateShelved(society.Id, resident.Id, DateTime.UtcNow.AddHours(-50));
        typeof(Package).GetProperty(nameof(Package.ShelfAssignedAtUtc))!.SetValue(overdue, DateTime.UtcNow.AddHours(-48));
        var underThreshold = CreateShelved(society.Id, resident.Id, DateTime.UtcNow.AddHours(-40));
        typeof(Package).GetProperty(nameof(Package.ShelfAssignedAtUtc))!.SetValue(underThreshold, DateTime.UtcNow.AddHours(-30));
        var fresh = CreateShelved(society.Id, resident.Id, DateTime.UtcNow.AddHours(-2));
        var dispatched = CreateShelved(society.Id, resident.Id, DateTime.UtcNow.AddHours(-50));
        dispatched.DispatchPackage();

        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(overdue);
        packages.Seed(underThreshold);
        packages.Seed(fresh);
        packages.Seed(dispatched);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);

        var list = new GetResidentPackagesQueryHandler(
            Mock.Of<IMapper>(),
            residents,
            packages,
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<SocietyDeliverySlotWindow>(),
            new InMemoryRepository<PackageIntake>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<Shelf>(),
            new InMemoryRepository<AuthorizedCollector>(),
            societies,
            NullLogger<GetResidentPackagesQueryHandler>.Instance);

        var inbox = await list.Handle(new GetResidentPackagesQuery(resident.Id), CancellationToken.None);
        Assert.NotNull(inbox);
        Assert.True(inbox!.Single(row => row.Id == overdue.Id).IsOverdue);
        Assert.True(inbox.Single(row => row.Id == overdue.Id).OverdueDays >= 2);
        Assert.False(inbox.Single(row => row.Id == underThreshold.Id).IsOverdue);
        Assert.False(inbox.Single(row => row.Id == fresh.Id).IsOverdue);
        Assert.False(inbox.Single(row => row.Id == dispatched.Id).IsOverdue);

        var detail = new GetResidentPackageDetailQueryHandler(
            Mock.Of<IMapper>(),
            residents,
            packages,
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<SocietyDeliverySlotWindow>(),
            new InMemoryRepository<PackageIntake>(),
            new InMemoryRepository<PackageReturn>(),
            new InMemoryRepository<PackageReturnImage>(),
            new InMemoryRepository<Shelf>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<AuthorizedCollector>(),
            Mock.Of<IParcelPhotoStore>(),
            new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), new RecordingUnitOfWork()),
            societies);

        var overdueDetail = await detail.Handle(new GetResidentPackageDetailQuery(resident.Id, overdue.Id), CancellationToken.None);
        var dispatchedDetail = await detail.Handle(new GetResidentPackageDetailQuery(resident.Id, dispatched.Id), CancellationToken.None);
        Assert.True(overdueDetail!.IsOverdue);
        Assert.False(dispatchedDetail!.IsOverdue);
    }

    private static Package CreateShelved(Guid societyId, Guid residentId, DateTime receivedAt)
    {
        var package = Package.Create(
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
            PackageStatus.Received,
            receivedAt);
        package.AssignShelf(Guid.NewGuid());
        package.ShelfPackage();
        return package;
    }
}
