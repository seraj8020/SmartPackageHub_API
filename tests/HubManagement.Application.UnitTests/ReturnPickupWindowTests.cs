using AutoMapper;
using HubManagement.Application.Returns.Commands;
using HubManagement.Application.Returns.DTOs;
using HubManagement.Application.Returns.Queries;
using HubManagement.Application.Returns.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartPackageHub.Common.Services.Messaging.Abstractions;
using SmartPackageHub.Common.Services.Messaging.Models;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class ReturnPickupWindowTests
{
    [Fact]
    public void Validator_AcceptsUpcomingWindowAndRejectsPastOrInvalidWindows()
    {
        var utcNow = new DateTime(2026, 12, 26, 6, 30, 0, DateTimeKind.Utc); // 12:00 IST
        var pastToday = ReturnPickupWindowValidator.Validate(
            new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc),
            society: null,
            utcNow: utcNow);
        Assert.NotNull(pastToday);

        var laterToday = ReturnPickupWindowValidator.Validate(
            new DateTime(2026, 12, 26, 15, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 26, 18, 0, 0, DateTimeKind.Utc),
            society: null,
            utcNow: utcNow);
        Assert.Null(laterToday);

        var tomorrow = ReturnPickupWindowValidator.Validate(
            new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc),
            society: null,
            utcNow: utcNow);
        Assert.Null(tomorrow);

        var halfProvided = ReturnPickupWindowValidator.Validate(
            new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc),
            null,
            society: null,
            utcNow: utcNow);
        Assert.NotNull(halfProvided);

        var inverted = ReturnPickupWindowValidator.Validate(
            new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc),
            society: null,
            utcNow: utcNow);
        Assert.NotNull(inverted);
    }

    [Fact]
    public async Task RequestReturn_PersistsPickupWindow_NotifiesStaff_AndSurfacesInStaffQueue()
    {
        var society = Society.Create(
            "Test Society",
            Address.Create(new AddressData("1 Road", "Bengaluru", "KA", "560001", "IN")),
            "ops@example.com",
            "9800000001");
        var resident = Resident.Create(
            society.Id,
            Guid.NewGuid(),
            "Priya Sharma",
            "+919876543210",
            "B",
            "402",
            true,
            (string?)null,
            true);

        var staffUser = User.Create(
            "hub.staff",
            ContactInfo.Create("staff@example.com"),
            Role.Create(RoleType.Staff),
            status: "Active",
            phoneNumber: "9123456789");
        var adminUser = User.Create(
            "soc.admin",
            ContactInfo.Create("admin@example.com"),
            Role.Create(RoleType.Admin),
            status: "Active",
            phoneNumber: "9999999999");

        var package = Package.Create(
            society.Id,
            resident.Id,
            shelfId: null,
            staffUser.Id,
            "SPH-RET-1",
            PackageDimensions.Create(1, 10, 10, 10),
            "Flipkart",
            "AWB-RET-1",
            "Priya Sharma",
            "B",
            "402",
            PackageStatus.Delivered,
            DateTime.UtcNow.AddDays(-1),
            pkgNumber: "PKG-500");

        var delivery = Delivery.Create(
            society.Id,
            package.Id,
            staffUser.Id,
            resident.Id,
            otpLogId: null,
            batchId: null,
            method: "DoorDelivery",
            deliveredAt: DateTime.UtcNow.AddHours(-2),
            notes: "Delivered to flat");
        delivery.CompleteDelivery();

        var packages = new InMemoryRepository<Package>();
        packages.Seed(package);
        var returns = new InMemoryRepository<PackageReturn>();
        var deliveries = new InMemoryRepository<Delivery>();
        deliveries.Seed(delivery);
        var carrierPolicies = new InMemoryRepository<SocietyCarrierReturnPolicy>();
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var notifications = new InMemoryRepository<Notification>();
        var auditLogs = new InMemoryRepository<AuditLog>();
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var userSocieties = new InMemoryRepository<UserSociety>();
        userSocieties.Seed(UserSociety.Create(staffUser.Id, society.Id));
        userSocieties.Seed(UserSociety.Create(adminUser.Id, society.Id));
        var users = new InMemoryRepository<User>();
        users.Seed(staffUser);
        users.Seed(adminUser);

        var enqueued = new List<OutboundMessageWorkItem>();
        var queue = new Mock<IOutboundMessageQueue>();
        queue
            .Setup(q => q.EnqueueAsync(It.IsAny<OutboundMessageWorkItem>(), It.IsAny<CancellationToken>()))
            .Callback<OutboundMessageWorkItem, CancellationToken>((item, _) => enqueued.Add(item))
            .Returns(Task.CompletedTask);

        var unitOfWork = new RecordingUnitOfWork();
        var handler = new RequestPackageReturnCommandHandler(
            packages,
            returns,
            deliveries,
            carrierPolicies,
            residents,
            notifications,
            auditLogs,
            queue.Object,
            NullLogger<RequestPackageReturnCommandHandler>.Instance,
            unitOfWork,
            societies,
            userSocieties,
            users);

        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var pickupStart = DateTime.SpecifyKind(tomorrow.AddHours(15), DateTimeKind.Utc);
        var pickupEnd = DateTime.SpecifyKind(tomorrow.AddHours(18), DateTimeKind.Utc);
        var pickupLabel = $"{tomorrow:dd MMM}, 3-6";

        var result = await handler.Handle(
            new RequestPackageReturnCommand(
                package.Id,
                new RequestPackageReturnRequest
                {
                    ResidentId = resident.Id,
                    Reason = "DamagedInside",
                    Note = "Ring bell twice",
                    PickupWindowStartUtc = pickupStart,
                    PickupWindowEndUtc = pickupEnd,
                    PickupWindowLabel = pickupLabel,
                }),
            CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        Assert.NotNull(result.Return);
        Assert.Equal(pickupStart, result.Return!.PickupWindowStartUtc);
        Assert.Equal(pickupEnd, result.Return.PickupWindowEndUtc);
        Assert.Equal(pickupLabel, result.Return.PickupWindowLabel);
        Assert.Contains(pickupLabel, result.Message, StringComparison.Ordinal);

        // Staff Push + SMS notifications created only for active Staff users (not Admin), plus resident Push + SMS.
        var staffNotifications = notifications.Items
            .Where(n => string.Equals(n.Content.TemplateName, "StaffReturnPickupRequested", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(2, staffNotifications.Count);
        Assert.Contains(staffNotifications, n =>
            n.Channel.Type == ChannelType.Push &&
            string.Equals(n.Channel.Destination, staffUser.Id.ToString("D"), StringComparison.Ordinal) &&
            n.Content.Body.Contains(pickupLabel, StringComparison.Ordinal) &&
            n.Content.Body.Contains("B-402", StringComparison.Ordinal));
        Assert.Contains(staffNotifications, n =>
            n.Channel.Type == ChannelType.SMS &&
            string.Equals(n.Channel.Destination, "9123456789", StringComparison.Ordinal));
        Assert.Equal(2, enqueued.Count); // 1 resident SMS + 1 staff SMS

        // Staff returns queue reflects the scheduled pickup time.
        var listHandler = new ListSocietyPackageReturnsQueryHandler(
            Mock.Of<IMapper>(),
            returns,
            new InMemoryRepository<PackageReturnImage>(),
            packages,
            residents,
            new InMemoryRepository<Shelf>(),
            new InMemoryRepository<PackageIntake>());

        var listed = await listHandler.Handle(
            new ListSocietyPackageReturnsQuery(society.Id, OpenOnly: true),
            CancellationToken.None);
        var queued = Assert.Single(listed);
        Assert.Equal(pickupStart, queued.PickupWindowStartUtc);
        Assert.Equal(pickupEnd, queued.PickupWindowEndUtc);
        Assert.Equal(pickupLabel, queued.PickupWindowLabel);
    }
}
