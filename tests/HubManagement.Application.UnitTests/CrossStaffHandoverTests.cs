using HubManagement.Application.Analytics.Services;
using HubManagement.Application.PackageHub.Commands;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Scans.Commands;
using HubManagement.Application.Scans.DTOs;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartPackageHub.Common.Services.Storage.Abstractions;

namespace HubManagement.Application.UnitTests;

public sealed class CrossStaffHandoverTests
{
    [Fact]
    public async Task Deliver_AllowsAnotherSocietyStaffAndRecordsThatStaff()
    {
        var fixture = CreateFixture(PackageStatus.Dispatched);
        var result = await fixture.Deliver.Handle(
            new DeliverPackageCommand(
                fixture.Package.Id,
                new DeliverPackageRequest
                {
                    Token = fixture.Otp,
                    Method = "CounterPickup",
                    StaffUserId = fixture.HandoverStaff.Id,
                },
                [fixture.Package.SocietyId],
                fixture.HandoverStaff.Id),
            CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(PackageStatus.Delivered, fixture.Package.Status);
        Assert.Equal(fixture.HandoverStaff.Id, Assert.Single(fixture.Deliveries.Items).HandedByUserId);
        var hop = Assert.Single(fixture.Hops.Items);
        Assert.Equal(PackageCustodyHopKinds.Delivered, hop.Kind);
        Assert.Equal(fixture.HandoverStaff.Id, hop.StaffUserId.GetValueOrDefault());
        Assert.Equal(fixture.HandoverStaff.Username, hop.StaffUsername);
        Assert.NotEqual(fixture.IntakeStaff.Id, hop.StaffUserId);
    }

    [Fact]
    public async Task Dispatch_RecordsTheStaffWhoDispatched()
    {
        var fixture = CreateFixture(PackageStatus.Shelved);
        var result = await fixture.Dispatch.Handle(
            new DispatchPackageCommand(fixture.Package.Id, fixture.HandoverStaff.Id),
            CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        var hop = Assert.Single(fixture.Hops.Items);
        Assert.Equal(PackageCustodyHopKinds.OutForDoorDelivery, hop.Kind);
        Assert.Equal(fixture.HandoverStaff.Id, hop.StaffUserId.GetValueOrDefault());
        Assert.Equal(fixture.HandoverStaff.Username, hop.StaffUsername);
    }

    [Fact]
    public async Task ScanHandover_RecordsTheStaffWhoHandedOver()
    {
        var fixture = CreateFixture(PackageStatus.Shelved);
        var result = await fixture.Scan.Handle(
            new ScanHandoverCommand(
                new ScanHandoverRequest { Code = fixture.Package.Id.ToString() },
                fixture.HandoverStaff.Id),
            CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(fixture.HandoverStaff.Id, Assert.Single(fixture.Deliveries.Items).HandedByUserId);
        var hop = Assert.Single(fixture.Hops.Items);
        Assert.Equal(fixture.HandoverStaff.Id, hop.StaffUserId.GetValueOrDefault());
        Assert.Equal(fixture.HandoverStaff.Username, hop.StaffUsername);
    }

    private static Fixture CreateFixture(PackageStatus status)
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var intakeStaff = User.Create("ramesh", ContactInfo.Create("ramesh@example.test"), Role.Create(RoleType.Staff));
        var handoverStaff = User.Create("suresh", ContactInfo.Create("suresh@example.test"), Role.Create(RoleType.Staff));
        var package = Package.Create(
            societyId,
            resident.Id,
            null,
            intakeStaff.Id,
            "SPH" + Guid.NewGuid().ToString("N")[..10],
            PackageDimensions.Create(1, 1, 1, 1),
            "Delhivery",
            "DL" + Guid.NewGuid().ToString("N")[..10],
            "Priya Sharma",
            "A",
            "101",
            status,
            DateTime.UtcNow);

        const string otp = "123456";
        var packages = new InMemoryRepository<Package>();
        var deliveries = new InMemoryRepository<Delivery>();
        var otpLogs = new InMemoryRepository<OtpLog>();
        var hops = new InMemoryRepository<PackageCustodyHop>();
        var users = new InMemoryRepository<User>();
        var residents = new InMemoryRepository<Resident>();
        packages.Seed(package);
        residents.Seed(resident);
        users.Seed(intakeStaff);
        users.Seed(handoverStaff);
        otpLogs.Seed(OtpLog.Generate(societyId, resident.Id, package.Id, otp, TimeSpan.FromDays(1), "Pickup"));

        var photos = Mock.Of<IParcelPhotoStore>();
        var unitOfWork = new RecordingUnitOfWork();
        var purge = new ResidentOperationalPiiPurgeService(
            packages,
            new InMemoryRepository<PackageIntake>(),
            deliveries,
            new InMemoryRepository<PackageDeliveryEvidence>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<PackageReturn>(),
            new InMemoryRepository<PackageReturnImage>(),
            hops,
            new InMemoryRepository<DeliverySlot>(),
            otpLogs,
            new InMemoryRepository<Notification>(),
            new InMemoryRepository<AuthorizedCollector>(),
            new InMemoryRepository<SupportRequest>(),
            new InMemoryRepository<GuestAccess>(),
            new InMemoryRepository<VacationHold>(),
            residents,
            photos,
            unitOfWork,
            NullLogger<ResidentOperationalPiiPurgeService>.Instance);

        var deliver = new DeliverPackageCommandHandler(
            packages,
            deliveries,
            otpLogs,
            hops,
            users,
            new InMemoryRepository<PackageDeliveryEvidence>(),
            new InMemoryRepository<VacationHold>(),
            new InMemoryRepository<AuthorizedCollector>(),
            photos,
            NullLogger<DeliverPackageCommandHandler>.Instance,
            purge,
            new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), unitOfWork),
            unitOfWork);
        var dispatch = new DispatchPackageCommandHandler(
            packages,
            hops,
            users,
            new InMemoryRepository<VacationHold>(),
            new InMemoryRepository<AuthorizedCollector>(),
            NullLogger<DispatchPackageCommandHandler>.Instance,
            unitOfWork);
        var scan = new ScanHandoverCommandHandler(
            packages,
            deliveries,
            hops,
            users,
            NullLogger<ScanHandoverCommandHandler>.Instance,
            unitOfWork);

        return new Fixture(package, intakeStaff, handoverStaff, otp, deliveries, hops, deliver, dispatch, scan);
    }

    private sealed record Fixture(
        Package Package,
        User IntakeStaff,
        User HandoverStaff,
        string Otp,
        InMemoryRepository<Delivery> Deliveries,
        InMemoryRepository<PackageCustodyHop> Hops,
        DeliverPackageCommandHandler Deliver,
        DispatchPackageCommandHandler Dispatch,
        ScanHandoverCommandHandler Scan);
}
