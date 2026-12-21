using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Core.UnitTests;

public sealed class EntityEdgeCoverageTests
{
    [Fact]
    public void PackageSocietyResidentAndReturn_RejectInvalidTransitions()
    {
        var societyId = Guid.NewGuid();
        var residentId = Guid.NewGuid();
        var package = Package.Create(societyId, residentId, null, Guid.NewGuid(), "DL12345678", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DL12345678", "Priya", "A", "101", PackageStatus.Received, DateTime.UtcNow);
        Assert.Throws<ArgumentException>(() => package.SetPreferredDeliveryMethod("Bike"));
        package.SetPreferredDeliveryMethod("doordelivery");
        Assert.Equal("DoorDelivery", package.PreferredDeliveryMethod);
        package.ShelfPackage();
        Assert.Throws<InvalidOperationException>(() => package.ShelfPackage());
        Assert.Throws<InvalidOperationException>(() => package.DeliverPackage());
        package.DispatchPackage();
        Assert.Throws<InvalidOperationException>(() => package.DispatchPackage());
        package.DeliverPackage();
        package.MarkCollected();
        package.BeginReturn();
        package.SyncReturnStatus(PackageReturnStatus.ReturnReceived);
        package.SyncReturnStatus(PackageReturnStatus.ReturnShelved);
        package.SyncReturnStatus(PackageReturnStatus.ReturnPickedByCourier);
        package.SyncReturnStatus(PackageReturnStatus.ReturnClosed);
        Assert.Throws<ArgumentOutOfRangeException>(() => package.SyncReturnStatus((PackageReturnStatus)99));
        package.AnonymiseForRetention(DateTime.UtcNow);
        package.AnonymiseForRetention(DateTime.UtcNow);
        package.RedactRecipientNameForErasure();

        var cod = Package.Create(societyId, residentId, null, Guid.NewGuid(), "DLCOD0002", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DLCOD0002", "Priya", "A", "101", PackageStatus.Received, DateTime.UtcNow, isCod: true, codAmount: 50);
        Assert.Throws<InvalidOperationException>(() => cod.ShelfPackage());
        Assert.Throws<InvalidOperationException>(() => package.ApproveCod());
        Assert.Throws<InvalidOperationException>(() => package.RejectCod());
        cod.ApproveCod();
        Assert.Throws<InvalidOperationException>(() => cod.ApproveCod());
        var rejected = Package.Create(societyId, residentId, null, Guid.NewGuid(), "DLCOD0003", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DLCOD0003", "Priya", "A", "101", PackageStatus.Received, DateTime.UtcNow, isCod: true, codAmount: 50);
        rejected.RejectCod();
        Assert.Throws<InvalidOperationException>(() => rejected.RejectCod());

        var unshelved = Package.Create(societyId, residentId, null, Guid.NewGuid(), "DLFAIL0001", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DLFAIL0001", "Priya", "A", "101", PackageStatus.Dispatched, DateTime.UtcNow);
        Assert.Throws<InvalidOperationException>(() => unshelved.ReShelveAfterFailedDelivery());
        var received = Package.Create(societyId, residentId, null, Guid.NewGuid(), "DLFAIL0002", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DLFAIL0002", "Priya", "A", "101", PackageStatus.Received, DateTime.UtcNow);
        Assert.Throws<InvalidOperationException>(() => received.ReShelveAfterFailedDelivery());
        Assert.Throws<InvalidOperationException>(() => received.BeginReturn());

        var society = Society.Create("Edge Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        Assert.Throws<ArgumentOutOfRangeException>(() => society.ConfigureOffboardCoolOffDays(10));
        society.RecordExport(Guid.NewGuid(), DateTime.UtcNow);
        Assert.Throws<ArgumentException>(() => society.RecordExport(Guid.Empty, DateTime.UtcNow));
        var notExported = Society.Create("No Export", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        Assert.Throws<InvalidOperationException>(() => notExported.StartCoolOff(Guid.NewGuid(), 40, DateTime.UtcNow));
        var exported = Society.Create("Export Edge", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        exported.RecordExport(Guid.NewGuid(), DateTime.UtcNow);
        Assert.Throws<ArgumentException>(() => exported.StartCoolOff(Guid.Empty, 40, DateTime.UtcNow));
        exported.StartCoolOff(Guid.NewGuid(), 40, DateTime.UtcNow.AddDays(-41));
        Assert.Throws<InvalidOperationException>(() => exported.ConfigureOffboardCoolOffDays(40));
        Assert.Throws<InvalidOperationException>(() => exported.StartCoolOff(Guid.NewGuid(), 40, DateTime.UtcNow));
        Assert.Throws<ArgumentException>(() => exported.MarkWiped(Guid.Empty, DateTime.UtcNow));
        exported.MarkWiped(Guid.NewGuid(), DateTime.UtcNow);
        Assert.Throws<InvalidOperationException>(() => exported.MarkWiped(Guid.NewGuid(), DateTime.UtcNow));
        Assert.Throws<InvalidOperationException>(() => exported.RecordExport(Guid.NewGuid(), DateTime.UtcNow));
        exported.AnonymiseAfterWipe();
        Assert.Throws<ArgumentException>(() => exported.Rename(" "));
        Assert.Throws<ArgumentNullException>(() => exported.ChangeAddress(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => exported.ConfigureOverdueAndReminderPolicies(0, new TimeOnly(10, 0), "Asia/Kolkata"));
        Assert.Throws<ArgumentException>(() => exported.ConfigureOverdueAndReminderPolicies(24, new TimeOnly(10, 0), " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => exported.ConfigureDeliveredPackageRetention(6, "Anonymise"));
        Assert.Throws<ArgumentException>(() => exported.ConfigureDeliveredPackageRetention(18, "Archive"));
        exported.ConfigureDeliveredPackageRetention(18, "anonymise");
        society.MarkOffboarded();
        society.MarkOffboarded();

        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, new Uri("https://example.com/a.png"), true);
        Assert.Throws<ArgumentException>(() => Resident.Create(societyId, Guid.NewGuid(), " ", "9876543210", "A", "101", true, (Uri?)null, true));
        Assert.Throws<ArgumentException>(() => Resident.Create(societyId, Guid.NewGuid(), "Priya", " ", "A", "101", true, (Uri?)null, true));
        Assert.Throws<ArgumentException>(() => Resident.Create(societyId, Guid.NewGuid(), "Priya", "9876543210", " ", "101", true, (Uri?)null, true));
        Assert.Throws<ArgumentException>(() => Resident.Create(societyId, Guid.NewGuid(), "Priya", "9876543210", "A", " ", true, (Uri?)null, true));
        resident.ScheduleVacationHold(societyId, Guid.NewGuid(), DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(2), true);
        Assert.Throws<InvalidOperationException>(() => resident.ScheduleVacationHold(societyId, Guid.NewGuid(), DateTime.UtcNow.Date.AddDays(1), DateTime.UtcNow.Date.AddDays(3), true));
        Assert.True(resident.IsPackageDeliveryPaused(DateTime.UtcNow.Date.AddDays(1)));
        Assert.Throws<ArgumentNullException>(() => resident.ChangeUnit(null!));
        Assert.Throws<ArgumentException>(() => resident.UpdateAdminManagedDetails(" ", "9876543210", "A", "101", true, societyId));
        Assert.Throws<ArgumentException>(() => resident.UpdateAdminManagedDetails("Priya", " ", "A", "101", true, societyId));
        Assert.Throws<ArgumentException>(() => resident.UpdateAdminManagedDetails("Priya", "9876543210", " ", "101", true, societyId));
        Assert.Throws<ArgumentException>(() => resident.UpdateAdminManagedDetails("Priya", "9876543210", "A", " ", true, societyId));
        Assert.Throws<ArgumentException>(() => resident.UpdateAdminManagedDetails("Priya", "9876543210", "A", "101", true, Guid.Empty));
        Assert.Throws<ArgumentNullException>(() => resident.AddMembership(null!));

        var packageReturn = PackageReturn.Create(Guid.NewGuid(), societyId, residentId, PackageReturnReason.DamagedInside, null);
        Assert.Throws<ArgumentException>(() => PackageReturn.Create(Guid.Empty, societyId, residentId, PackageReturnReason.DamagedInside, null));
        Assert.Throws<ArgumentException>(() => PackageReturn.Create(Guid.NewGuid(), Guid.Empty, residentId, PackageReturnReason.DamagedInside, null));
        Assert.Throws<ArgumentException>(() => PackageReturn.Create(Guid.NewGuid(), societyId, Guid.Empty, PackageReturnReason.DamagedInside, null));
        Assert.Throws<ArgumentException>(() => PackageReturn.Create(Guid.NewGuid(), societyId, residentId, PackageReturnReason.DamagedInside, new string('n', 241)));
        Assert.Throws<InvalidOperationException>(() => packageReturn.AssignReturnShelf(Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => packageReturn.MarkReceived(Guid.Empty));
        packageReturn.MarkReceived(Guid.NewGuid());
        Assert.Throws<InvalidOperationException>(() => packageReturn.MarkReceived(Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => packageReturn.AssignReturnShelf(Guid.Empty));
        packageReturn.AssignReturnShelf(Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => packageReturn.MarkCourierPickedUp(new string('n', 501)));
        Assert.Throws<ArgumentException>(() => packageReturn.MarkCourierPickedUp("ok", new string('a', 101)));
        packageReturn.AddPhoto("a.jpg", "h", "image/jpeg", 1, 0);
        packageReturn.AddPhoto("b.jpg", "h", "image/jpeg", 1, 1);
        packageReturn.AddPhoto("c.jpg", "h", "image/jpeg", 1, 2);
        Assert.Throws<InvalidOperationException>(() => packageReturn.AddPhoto("d.jpg", "h", "image/jpeg", 1, 0));
        var fresh = PackageReturn.Create(Guid.NewGuid(), societyId, residentId, PackageReturnReason.DamagedInside, null);
        Assert.Throws<ArgumentOutOfRangeException>(() => fresh.AddPhoto("a.jpg", "h", "image/jpeg", 1, 3));
        Assert.Throws<InvalidOperationException>(() => fresh.MarkCourierPickedUp());
        fresh.Close();
        Assert.Throws<InvalidOperationException>(() => fresh.Close());
    }

    [Fact]
    public void ConsentReceiptWindowAndOutcome_RejectInvalidValues()
    {
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "Web", "n", "p", true, false, false));
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), DateTime.UtcNow, "Web", "n", "p", true, false, false));
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, DateTime.UtcNow, "Web", "n", "p", true, false, false));
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "Web", "n", "p", true, false, false, "Withdraw"));
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "Web", " ", "p", true, false, false));
        Assert.Throws<ArgumentException>(() => ConsentLog.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "Web", "n", " ", true, false, false));
        Assert.Throws<ArgumentException>(() => ConsentLog.NormaliseChannel("Kiosk"));
        Assert.Throws<ArgumentException>(() => ConsentLog.NormaliseAction("Nope"));
        Assert.Equal("Update", ConsentLog.NormaliseAction("update"));

        Assert.Throws<ArgumentException>(() => DigitalSignOffReceipt.Create(Guid.NewGuid(), " ", "Amazon", "Agent", "9876543210", Guid.NewGuid(), 1));
        Assert.Throws<ArgumentException>(() => DigitalSignOffReceipt.Create(Guid.NewGuid(), "R1", " ", "Agent", "9876543210", Guid.NewGuid(), 1));
        Assert.Throws<ArgumentException>(() => DigitalSignOffReceipt.Create(Guid.NewGuid(), "R1", "Amazon", " ", "9876543210", Guid.NewGuid(), 1));
        Assert.Throws<ArgumentException>(() => DigitalSignOffReceipt.Create(Guid.NewGuid(), "R1", "Amazon", "Agent", " ", Guid.NewGuid(), 1));
        Assert.Throws<ArgumentException>(() => DigitalSignOffReceipt.Create(Guid.NewGuid(), "R1", "Amazon", "Agent", "9876543210", Guid.Empty, 1));
        var receipt = DigitalSignOffReceipt.Create(Guid.NewGuid(), "R1", "Amazon", "Agent", "9876543210", Guid.NewGuid(), 1);
        Assert.Throws<ArgumentException>(() => receipt.AcknowledgeReceipt(" "));
        receipt.AcknowledgeReceipt("signed");

        Assert.Throws<ArgumentException>(() => SocietyDeliverySlotWindow.Create(Guid.Empty, new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 5, false, 1));
        Assert.Throws<ArgumentException>(() => SocietyDeliverySlotWindow.Create(Guid.NewGuid(), new TimeOnly(12, 0), new TimeOnly(9, 0), "Morning", 5, false, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SocietyDeliverySlotWindow.Create(Guid.NewGuid(), new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 0, false, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SocietyDeliverySlotWindow.Create(Guid.NewGuid(), new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 5, false, -1));
        Assert.Throws<ArgumentException>(() => SocietyDeliverySlotWindow.Create(Guid.NewGuid(), new TimeOnly(9, 0), new TimeOnly(12, 0), " ", 5, false, 1));
        var window = SocietyDeliverySlotWindow.Create(Guid.NewGuid(), new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 5, true, 1);
        Assert.Throws<ArgumentException>(() => window.Update(new TimeOnly(12, 0), new TimeOnly(9, 0), "Morning", 5, true, 1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.Update(new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 0, true, 1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.Update(new TimeOnly(9, 0), new TimeOnly(12, 0), "Morning", 5, true, 1001, true));
        Assert.Throws<ArgumentException>(() => window.Update(new TimeOnly(9, 0), new TimeOnly(12, 0), " ", 5, true, 1, true));
        window.Update(new TimeOnly(10, 0), new TimeOnly(13, 0), "Late morning", 4, false, 2, false);

        Assert.Throws<ArgumentException>(() => DeliveryAttemptOutcome.From(" "));
        Assert.Equal(DeliveryAttemptOutcome.ResidentUnavailable, DeliveryAttemptOutcome.From("residentunavailable"));
        Assert.Equal(DeliveryAttemptOutcome.Refused, DeliveryAttemptOutcome.From("Refused"));
        Assert.Equal("Other", DeliveryAttemptOutcome.From("Other").ToString());
        Assert.Throws<ArgumentException>(() => DeliveryAttemptOutcome.From("Lost"));
    }
}
