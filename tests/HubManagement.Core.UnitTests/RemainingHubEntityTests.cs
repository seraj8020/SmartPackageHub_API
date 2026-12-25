using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Core.UnitTests;

public sealed class RemainingHubEntityTests
{
    [Fact]
    public void ReturnsShelvesUsersAndCollectors_FollowLifecycle()
    {
        var societyId = Guid.NewGuid();
        var packageId = Guid.NewGuid();
        var residentId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var packageReturn = PackageReturn.Create(packageId, societyId, residentId, PackageReturnReason.NotAsExpected, "Wrong size");
        var photo = packageReturn.AddPhoto("returns/1.jpg", "abc", "image/jpeg", 12, 0);
        packageReturn.MarkReceived(staffId);
        packageReturn.AssignReturnShelf(Guid.NewGuid());
        packageReturn.MarkCourierPickedUp("Collected", "RET123456");
        photo.ScrubForRetention();
        packageReturn.ScrubForRetention();

        var other = PackageReturn.Create(packageId, societyId, residentId, PackageReturnReason.Other, "Damaged box");
        other.Close();

        var shelf = Shelf.Create(societyId, "A-01-1", "A", false, 2, ShelfLocation.Create("A", "01", 1));
        shelf.Update("A-01-2", "A", true, 3, ShelfLocation.Create("A", "01", 2), true);

        var user = User.Create("staff.one", ContactInfo.Create("staff.one@example.com"), Role.Create(RoleType.Staff), passwordHash: "hash", phoneNumber: "9876543210");
        user.LinkToSociety(societyId);
        user.ChangeUsername("staff.two");
        user.ChangeContact(ContactInfo.Create("staff.two@example.com"));
        user.ChangeRole(Role.Create(RoleType.Admin));
        user.ChangeStatus("Active");
        user.SetPasswordHash("hash-2");
        user.SetPhoneNumber("9876543211");
        user.ApplySoftErasure(Guid.NewGuid());

        var intake = PackageIntake.Create(packageId, staffId, DateTime.UtcNow, "MATCHED", "label", 12, "req-1");
        intake.RecordLabelScan(Guid.NewGuid(), DateTime.UtcNow, "MATCHED", "label", 8, "req-1", "DL12345678", true, "dent", "damage/1.jpg");
        intake.ClearSensitiveData();

        var collector = AuthorizedCollector.Create(packageId, societyId, residentId, "Ravi Kumar", "9876500011", "Brother", DateTime.UtcNow.AddHours(4));
        Assert.True(collector.IsValidAt(DateTime.UtcNow));
        collector.Revoke();
        collector.ScrubForErasure();

        var hold = VacationHold.Create(societyId, residentId, DateTime.UtcNow.Date.AddDays(1), DateTime.UtcNow.Date.AddDays(3), true);
        Assert.True(hold.CoversDate(DateTime.UtcNow.Date.AddDays(2)));
        hold.Reschedule(DateTime.UtcNow.Date.AddDays(2), DateTime.UtcNow.Date.AddDays(4));
        hold.Cancel();

        var faq = FaqArticle.Create("Pickup", "How do I collect?", "Show the OTP at the desk.", 1);
        faq.Update("Returns", "How do I return?", "Hand the parcel back at the desk.", 2, false);

        var consent = ConsentLog.Create(residentId, Guid.NewGuid(), societyId, DateTime.UtcNow, "mobile", "2026-12-18b", "2026-12-18b", true, false, false, "accept");
        var withdrawn = ConsentLog.Create(residentId, Guid.NewGuid(), societyId, DateTime.UtcNow, "Web", "2026-12-18b", "2026-12-18b", false, false, false, "Withdraw");

        var slot = DeliverySlot.Create(societyId, residentId, packageId, DateTime.UtcNow, DateTime.UtcNow.AddHours(3), "default");
        slot.Reschedule(DateTime.UtcNow.AddHours(1), DateTime.UtcNow.AddHours(4));
        slot.Cancel();

        Assert.Equal("ReturnPickedByCourier", packageReturn.Status.ToString());
        Assert.Equal("ReturnClosed", other.Status.ToString());
        Assert.Equal("A-01-2", shelf.Code);
        Assert.Equal("Erased", user.Status);
        Assert.Equal("purged", intake.ClientRequestId);
        Assert.False(collector.IsActive);
        Assert.False(hold.IsActive);
        Assert.False(faq.IsPublished);
        Assert.Equal("Accept", consent.Action);
        Assert.Equal("Withdraw", withdrawn.Action);
        Assert.Equal("cancelled", slot.Status);
    }

    [Fact]
    public void SocietyResidentNotificationAndValueObjects_CoverRemainingBranches()
    {
        var society = Society.Create(
            "Coverage Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.com",
            "9800000001");
        society.MarkOnboarded(DateTime.UtcNow);
        society.Rename("Coverage Society Updated");
        society.ChangeAddress(Address.Create(new AddressData("2 Test Street", "Bengaluru", "KA", "560001", "IN")));
        society.ChangeContact("ops@example.com", "9800000002");
        society.ConfigureOverdueAndReminderPolicies(24, new TimeOnly(18, 0), "Asia/Kolkata");
        society.ConfigureDeliveredPackageRetention(18, "HardDelete");
        society.ConfigureOffboardCoolOffDays(45);
        society.MarkOffboarded();

        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, "https://example.com/a.png", true);
        resident.ChangeUnit(UnitNumber.Create("102"));
        resident.UpdateAdminManagedDetails("Priya S", "9876543210", "A", "102", true, society.Id);
        resident.ApplySoftErasure(Guid.NewGuid());

        var notification = Notification.Create(
            society.Id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            NotificationChannel.Create(ChannelType.SMS, "9876543210"),
            MessageContent.Create("ParcelReady", "Package ready"));
        notification.MarkAsFailed("carrier rejected");

        var location = ShelfLocation.Create("B", "02", 1);
        location.Relocate("B", "03", 2);

        Assert.False(society.IsLive);
        Assert.Equal("ERASED", resident.Unit?.Value);
        Assert.False(resident.IsActive);
        Assert.Equal(NotificationStatus.Failed, notification.Status);
        Assert.Equal("03", location.Aisle);
        Assert.Equal("DL12345678", TrackingNumber.Create("DL12345678").Value);
        Assert.True(PackageDimensions.Create(1, 2, 3, 4).Weight > 0);
        Assert.Equal("123456", OtpToken.Create("123456").Value);
        Assert.False(ExpiryTime.Create(DateTime.UtcNow.AddMinutes(5)).IsExpired);
        Assert.Equal("Completed", DeliveryStatus.Completed.Value);
        Assert.True(ValidityPeriod.Create(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1)).IsActive(DateTime.UtcNow));
        Assert.Throws<ArgumentException>(() => VacationHold.Create(society.Id, Guid.NewGuid(), DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.Date.AddDays(1), true));
        Assert.Throws<ArgumentException>(() => PackageReturn.Create(Guid.NewGuid(), society.Id, Guid.NewGuid(), PackageReturnReason.Other, " "));
        Assert.Throws<ArgumentException>(() => FaqArticle.Create("P", "How?", "Answer here", 1));
    }
}
