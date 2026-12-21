using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Core.UnitTests;

public sealed class IntakeLifecycleEntityTests
{
    [Fact]
    public void Package_MovesFromReceivedThroughDelivery()
    {
        var package = CreatePackage();

        package.AssignShelf(Guid.NewGuid());
        package.ShelfPackage();
        package.DispatchPackage();
        package.DeliverPackage();

        Assert.Equal(PackageStatus.Delivered, package.Status);
        Assert.True(package.IsTerminalForErasure);
    }

    [Fact]
    public void Package_RejectsDispatchBeforeShelving()
    {
        var package = CreatePackage();

        var error = Assert.Throws<InvalidOperationException>(package.DispatchPackage);

        Assert.Contains("shelved", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Package_CanBeReshelvedAfterFailedDelivery()
    {
        var package = CreatePackage();
        package.AssignShelf(Guid.NewGuid());
        package.ShelfPackage();
        package.DispatchPackage();
        package.SetPreferredDeliveryMethod("DoorDelivery");

        package.ReShelveAfterFailedDelivery();

        Assert.Equal(PackageStatus.Shelved, package.Status);
        Assert.Equal("DoorDelivery", package.PreferredDeliveryMethod);
    }

    [Fact]
    public void Society_TracksOnboardingAndRetentionPolicy()
    {
        var society = Society.Create(
            "Intake Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.test",
            "9800000001");

        society.MarkOnboarded(DateTime.UtcNow);
        society.Rename("Intake Society Updated");
        society.ChangeContact("ops@example.test", "9800000002");
        society.ConfigureDeliveredPackageRetention(18, "Anonymise");
        society.ConfigureOverdueAndReminderPolicies(36, new TimeOnly(11, 0), "Asia/Kolkata");
        society.ChangeAddress(Address.Create(new AddressData("2 Test Street", "Bengaluru", "KA", "560002", "IN")));
        society.ConfigureOffboardCoolOffDays(45);
        society.RecordExport(Guid.NewGuid(), DateTime.UtcNow);

        Assert.Equal("Exported", society.OffboardPhase);

        Assert.True(society.IsLive);
        Assert.Equal("Intake Society Updated", society.Name);
        Assert.Equal(18, society.DeliveredPackageRetentionMonths);
    }

    [Fact]
    public void ResidentShelfAndUser_SupportIntakeSetup()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);
        resident.ChangeUnit(UnitNumber.Create("102"));
        resident.UpdateAdminManagedDetails("Priya S", "9876543210", "A", "102", true, societyId);
        resident.ApplySoftErasure(Guid.NewGuid());

        var shelf = Shelf.Create(societyId, "A-01-1", "A", false, 1, ShelfLocation.Create("A", "01", 1));
        shelf.Update("A-01-2", "A", false, 1, ShelfLocation.Create("A", "01", 2));

        var user = User.Create("staff-intake", ContactInfo.Create("staff@example.test"), Role.Create(RoleType.Staff), phoneNumber: "9876500001");
        user.LinkToSociety(societyId);
        user.ChangeStatus("Active");

        Assert.False(resident.IsActive);
        Assert.Equal("ERASED", resident.Unit?.Value);
        Assert.Equal("A-01-2", shelf.Code);
        Assert.Equal("staff-intake", user.Username);
    }

    [Fact]
    public void PackageReturn_MovesThroughCourierPickup()
    {
        var packageReturn = PackageReturn.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            PackageReturnReason.NotAsExpected,
            "Wrong size");

        packageReturn.MarkReceived(Guid.NewGuid());
        packageReturn.AssignReturnShelf(Guid.NewGuid());
        packageReturn.MarkCourierPickedUp("left at gate", "RET123456");

        Assert.False(packageReturn.IsOpen);
        Assert.Equal(PackageReturnStatus.ReturnPickedByCourier, packageReturn.Status);
    }

    [Fact]
    public void VacationHold_CoversDatesUntilCancelled()
    {
        var hold = VacationHold.Create(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(2), true);

        Assert.True(hold.CoversDate(DateTime.UtcNow.Date.AddDays(1)));
        hold.Cancel();
        Assert.False(hold.IsActive);
    }

    [Fact]
    public void FaqAndAuthorizedCollector_CanBeUpdatedAndRevoked()
    {
        var article = FaqArticle.Create("Pickup", "How do I collect a parcel?", "Show the pickup OTP at the hub.", 1);
        article.Update("Delivery", "When is a parcel overdue?", "Waiting parcels become overdue after the society threshold.", 2, false);

        var collector = AuthorizedCollector.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Ravi Kumar",
            "9876543211",
            "Brother",
            DateTime.UtcNow.AddDays(2));
        Assert.True(collector.IsValidAt(DateTime.UtcNow));
        collector.Revoke();

        Assert.False(article.IsPublished);
        Assert.False(collector.IsActive);
    }

    [Fact]
    public void CodPackage_RequiresApprovalBeforeShelving()
    {
        var package = Package.Create(
            Guid.NewGuid(),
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
            DateTime.UtcNow,
            isCod: true,
            codAmount: 250);

        var error = Assert.Throws<InvalidOperationException>(package.ShelfPackage);
        Assert.Contains("COD", error.Message, StringComparison.Ordinal);
        package.ApproveCod();
        package.AssignShelf(Guid.NewGuid());
        package.ShelfPackage();
        package.DispatchPackage();
        package.DeliverPackage();
        package.BeginReturn();
        package.SyncReturnStatus(PackageReturnStatus.ReturnReceived);

        Assert.Equal(PackageStatus.ReturnReceived, package.Status);
        Assert.Equal(CodApprovalStatus.Approved, package.CodApprovalStatus);
    }

    private static Package CreatePackage()
    {
        return Package.Create(
            Guid.NewGuid(),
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
