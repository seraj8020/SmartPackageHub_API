using HubManagement.Application.Analytics.Services;
using HubManagement.Application.Intake.Services;
using HubManagement.Application.PackageHub.Commands;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;

namespace HubManagement.Application.UnitTests;

public sealed class ShelfAssignmentConcurrencyTests
{
    [Fact]
    public async Task AssignShelf_RejectsASecondShelveOfTheSamePackage()
    {
        var fixture = CreateFixture();
        var first = await fixture.Handler.Handle(
            new AssignShelfCommand(fixture.Package.Id, "A-01-1"),
            CancellationToken.None);
        Assert.True(first.Succeeded);

        var second = await fixture.Handler.Handle(
            new AssignShelfCommand(fixture.Package.Id, "A-01-1"),
            CancellationToken.None);

        Assert.True(second.Conflict);
        Assert.Contains("Already shelved", second.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(fixture.OtpLogs.Items);
    }

    [Fact]
    public async Task AssignShelf_ReplaysTheSameReceiptForARepeatedIdempotencyKey()
    {
        var fixture = CreateFixture();
        var first = await fixture.Handler.Handle(
            new AssignShelfCommand(fixture.Package.Id, "A-01-1", IdempotencyKey: "shelf-retry-1"),
            CancellationToken.None);
        Assert.True(first.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(first.Receipt?.PickupOtp));

        var replay = await fixture.Handler.Handle(
            new AssignShelfCommand(fixture.Package.Id, "A-01-1", IdempotencyKey: "shelf-retry-1"),
            CancellationToken.None);

        Assert.True(replay.Succeeded);
        Assert.Equal(first.Receipt?.PickupOtp, replay.Receipt?.PickupOtp);
        Assert.Single(fixture.OtpLogs.Items);
        Assert.Single(fixture.Idempotency.Items);
    }

    [Fact]
    public async Task AssignShelf_DoesNotOverfillACapacityOneShelfOnTheNextAssignment()
    {
        var fixture = CreateFixture();
        var other = CreatePackage(fixture.Package.SocietyId, fixture.Package.ResidentId!.Value);
        fixture.Packages.Seed(other);

        var first = await fixture.Handler.Handle(
            new AssignShelfCommand(fixture.Package.Id, "A-01-1"),
            CancellationToken.None);
        var second = await fixture.Handler.Handle(
            new AssignShelfCommand(other.Id, "A-01-1"),
            CancellationToken.None);

        Assert.True(first.Succeeded);
        Assert.True(second.Conflict);
        Assert.Equal(PackageStatus.Received, other.Status);
    }

    private static Fixture CreateFixture()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var package = CreatePackage(societyId, resident.Id);
        var shelf = Shelf.Create(societyId, "A-01-1", "A", false, 1, ShelfLocation.Create("A", "01", 1));
        var packages = new InMemoryRepository<Package>();
        var residents = new InMemoryRepository<Resident>();
        var shelves = new InMemoryRepository<Shelf>();
        var otpLogs = new InMemoryRepository<OtpLog>();
        var idempotency = new InMemoryRepository<ShelfAssignIdempotency>();
        packages.Seed(package);
        residents.Seed(resident);
        shelves.Seed(shelf);

        var flags = new Mock<IFeatureFlags>();
        flags.SetupGet(item => item.CashOnDelivery).Returns(false);
        var handler = new AssignShelfCommandHandler(
            packages,
            new InMemoryRepository<PackageIntake>(),
            shelves,
            residents,
            otpLogs,
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<SocietyDeliverySlotWindow>(),
            new InMemoryRepository<Notification>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<PackageCustodyHop>(),
            new InMemoryRepository<User>(),
            idempotency,
            new IntakeNotificationChannel(),
            flags.Object,
            NullLogger<AssignShelfCommandHandler>.Instance,
            new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), new RecordingUnitOfWork()),
            new RecordingUnitOfWork());

        return new Fixture(handler, package, packages, otpLogs, idempotency);
    }

    private static Package CreatePackage(Guid societyId, Guid residentId) =>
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
            PackageStatus.Received,
            DateTime.UtcNow);

    private sealed record Fixture(
        AssignShelfCommandHandler Handler,
        Package Package,
        InMemoryRepository<Package> Packages,
        InMemoryRepository<OtpLog> OtpLogs,
        InMemoryRepository<ShelfAssignIdempotency> Idempotency);
}
