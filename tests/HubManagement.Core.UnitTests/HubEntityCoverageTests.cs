using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Core.UnitTests;

public sealed class HubEntityCoverageTests
{
    [Fact]
    public void OperationalEntities_RecordCustodyDeliveryAndEvidence()
    {
        var societyId = Guid.NewGuid();
        var package = CreatePackage(societyId);
        package.LinkResident(Guid.NewGuid());
        package.AssignSecureBag(Guid.NewGuid());
        package.LinkDigitalSignOffReceipt(Guid.NewGuid());
        package.ApplyVacationHold(Guid.NewGuid());
        package.DismissOverdueReminder(DateTime.UtcNow);
        package.AttachEvidenceImage();
        package.MarkCollected();
        package.RedactRecipientNameForErasure();
        package.AnonymiseForRetention(DateTime.UtcNow);
        package.MarkRetentionPurged(DateTime.UtcNow);

        var bag = SecureBag.Create(societyId, "SHB-BAG-1001", "BAR", "QR", "SEAL", "Large");
        bag.MarkAssigned("SEAL-2");
        bag.MarkAvailable();
        bag.Deactivate();
        bag.Activate();

        var receipt = DigitalSignOffReceipt.Create(societyId, "DSR-1", "Delhivery", "Ravi", "9876543210", Guid.NewGuid(), 1);
        receipt.AcknowledgeReceipt("signed");
        receipt.AddPackage(CreatePackage(societyId));

        var evidence = PackageDeliveryEvidence.Create(Guid.NewGuid(), package.Id, "Photo", "pod/1.jpg", "abc", "image/jpeg", 12, DateTime.UtcNow, "Priya");
        evidence.ScrubForRetention();

        var image = PackageImage.Create(package.Id, package.PackageIntake.Id, "label", "intake/1.jpg", "hash", DateTime.UtcNow);
        image.ScrubForRetention();

        var delivery = Delivery.Create(societyId, package.Id, Guid.NewGuid(), Guid.NewGuid(), null, null, "CounterPickup", DateTime.UtcNow, "ok");
        delivery.CompleteDelivery();
        var failed = Delivery.Create(societyId, package.Id, Guid.NewGuid(), Guid.NewGuid(), null, null, "DoorDelivery", DateTime.UtcNow, "missed");
        failed.MarkAttemptFailed(DeliveryAttemptOutcome.ResidentUnavailable, "not home");
        failed.RejectDelivery();

        Assert.Equal("REDACTED", package.RecipientName);
        Assert.Equal("Acknowledged", receipt.Status);
        Assert.Equal("Completed", delivery.Status.Value);
    }

    [Fact]
    public void SocietyRouteCourierAndSlotEntities_UpdateState()
    {
        var society = Society.Create(
            "Coverage Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.com",
            "9800000001");
        var exportId = Guid.NewGuid();
        society.RecordExport(exportId, DateTime.UtcNow);
        society.StartCoolOff(Guid.NewGuid(), 30, DateTime.UtcNow.AddDays(-40));
        society.MarkWiped(Guid.NewGuid(), DateTime.UtcNow);
        society.AnonymiseAfterWipe();

        var route = Route.Create(society.Id, Guid.NewGuid(), "Hub", "Tower A", 120, "manual", "poly", 60);
        route.AddStop("Tower A", Guid.NewGuid());
        route.AddStop("Tower A", Guid.NewGuid());
        route.Stops.First().MarkAsVisited();
        route.OptimizeRoute(route.Stops.Select(stop => stop.Id).Reverse());

        var agent = CourierAgent.Create(society.Id, "Delhivery", "Ravi", "9876543210", "KA01AB1234", "B1");
        agent.UpdateDetails("DTDC", "Ravi K", "9876543211", "KA01AB9999", "B2");
        agent.Deactivate();
        agent.Activate();

        var blacklist = CourierBlacklist.Create(society.Id, "Delhivery", "Ravi", "9876543210", "Unsafe");
        blacklist.Deactivate();

        var policy = SocietyCarrierReturnPolicy.Create(society.Id, "Amazon", 7);
        policy.ChangeReturnWindowDays(10);
        policy.RenameCarrier("Amazon India");

        var window = SocietyDeliverySlotWindow.Create(society.Id, new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 5, true, 1);
        var slot = DeliverySlot.Create(society.Id, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow.AddHours(3));
        var daily = AnalyticsDaily.Create(society.Id, DateOnly.FromDateTime(DateTime.UtcNow), 2, 1, 0);
        daily.ReplaceCounts(3, 2, 1, DateTime.UtcNow, "{\"Delhivery\":3}");
        var batch = DispatchBatch.Create(society.Id, Guid.NewGuid(), "A", "101", "Open");
        var hop = PackageCustodyHop.Create(Guid.NewGuid(), society.Id, "Shelved", DateTime.UtcNow, "Hub", "A-01", "A-01-1", Guid.NewGuid(), "staff", "ok");

        Assert.False(society.IsLive);
        Assert.Equal("Wiped", society.OffboardPhase);
        Assert.Equal(2, route.Stops.Count);
        Assert.True(agent.IsActive);
        Assert.False(blacklist.IsActive);
        Assert.Equal(10, policy.ReturnWindowDays);
        Assert.Equal("Morning", window.Label);
        Assert.Equal("booked", slot.Status);
        Assert.Equal(3, daily.PackagesReceived);
        Assert.Equal("Open", batch.Status);
        Assert.Equal("Shelved", hop.Kind);
    }

    [Fact]
    public void ResidentAccessMembershipAndNotifications_FollowLifecycle()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);
        var holdFrom = DateTime.UtcNow.Date.AddDays(1);
        resident.ScheduleVacationHold(societyId, Guid.NewGuid(), holdFrom, holdFrom.AddDays(2), true);
        Assert.True(resident.IsPackageDeliveryPaused(holdFrom.AddDays(1)));

        var membership = Membership.Create(
            resident.Id,
            societyId,
            SubscriptionTier.Gold,
            ValidityPeriod.Create(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30)),
            "Active",
            true);
        membership.UpgradeTier(SubscriptionTier.Silver, ValidityPeriod.Create(DateTime.UtcNow, DateTime.UtcNow.AddDays(10)));
        membership.ToggleAutoRenew(false);
        resident.AddMembership(membership);

        var guest = GuestAccess.Create(resident.Id, societyId, "Guest", "9876500000", DateTime.UtcNow, DateTime.UtcNow.AddHours(4));
        guest.ScrubForErasure();

        var otp = OtpLog.Generate(societyId, resident.Id, Guid.NewGuid(), "123456", TimeSpan.FromMinutes(10), "Pickup");
        Assert.True(otp.ValidateCollection("123456"));
        otp.MarkUsed();

        var notification = Notification.Create(
            societyId,
            resident.Id,
            Guid.NewGuid(),
            NotificationChannel.Create(ChannelType.SMS, "9876543210"),
            MessageContent.Create("ParcelReady", "Package ready"));
        notification.MarkAsSubmitted("req-1");
        notification.MarkAsSent();
        notification.MarkAsDelivered();

        var audit = AuditLog.Create(societyId, Guid.NewGuid(), "Package", Guid.NewGuid(), "Delivered", DateTime.UtcNow, "counter");
        var userSociety = UserSociety.Create(Guid.NewGuid(), societyId);
        var code = AccessCode.Create("hash");

        Assert.True(resident.HasActiveSubscription(DateTime.UtcNow));
        Assert.Equal("REDACTED", guest.GuestName);
        Assert.True(otp.IsUsed);
        Assert.Equal(NotificationStatus.Sent, notification.Status);
        Assert.NotNull(notification.DeliveredAt);
        Assert.Equal("Delivered", audit.Action);
        Assert.Equal(societyId, userSociety.SocietyId);
        Assert.Equal("hash", code.TokenHash);
        Assert.Equal(DeliveryAttemptOutcome.Refused, DeliveryAttemptOutcome.From("refused"));
        Assert.Equal(SubscriptionTier.Free, SubscriptionTier.Create("free"));
        Assert.True(AccessWindow.Create(DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(1)).IsValidAt(DateTime.UtcNow));
    }

    private static Package CreatePackage(Guid societyId)
    {
        return Package.Create(
            societyId,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            "SPH12345678",
            PackageDimensions.Create(1, 2, 3, 4),
            "Delhivery",
            "DL12345678",
            "Priya Sharma",
            "A",
            "101",
            PackageStatus.Received,
            DateTime.UtcNow);
    }
}
