using System.Reflection;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Retention.Services;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.UnitTests;

public sealed class RetentionOffboardAndPurgeUnitTests
{
    [Fact]
    public async Task DeliveredPackageRetention_AnonymisesAgedDeliveryAndWritesAudit()
    {
        var graph = RetentionGraph.Create(PackageStatus.Delivered, "Anonymise");
        graph.Photos.ThrowOnDelete = true;

        var summary = await graph.Service.RunAsync(CancellationToken.None);

        Assert.Equal(1, summary.AnonymisedCount);
        Assert.NotNull(graph.Package.RetentionPurgedAtUtc);
        Assert.Empty(graph.OtpLogs.Items);
        Assert.Contains(graph.AuditLogs.Items, log => string.Equals(log.Action, "DeliveredPackageRetentionPurge", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DeliveredPackageRetention_HardDeletesAgedPackage()
    {
        var graph = RetentionGraph.Create(PackageStatus.ReturnClosed, "HardDelete");

        var summary = await graph.Service.RunAsync(CancellationToken.None);

        Assert.Equal(1, summary.HardDeletedCount);
        Assert.Empty(graph.Packages.Items);
        Assert.Contains("arrival/aged.jpg", graph.Photos.Deleted);
    }

    [Fact]
    public async Task DeliveredPackageRetention_SkipsAuditWhenNoUsersExist()
    {
        var graph = RetentionGraph.Create(PackageStatus.Delivered, "Anonymise", seedUser: false);

        var summary = await graph.Service.RunAsync(CancellationToken.None);

        Assert.Equal(1, summary.AnonymisedCount);
        Assert.Empty(graph.AuditLogs.Items);
    }

    [Fact]
    public async Task OtpRetention_DeletesExpiredUnusedAndPostDeliveryPickupOtps()
    {
        var society = Society.Create(
            "OTP Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "otp@example.com",
            "9800000001");
        var residentId = Guid.NewGuid();
        var package = CreatePackage(society.Id, residentId, PackageStatus.Delivered, DateTime.UtcNow.AddDays(-20));
        var delivery = Delivery.Create(society.Id, package.Id, Guid.NewGuid(), residentId, null, null, "CounterPickup", DateTime.UtcNow.AddDays(-20), "done");
        delivery.CompleteDelivery();

        var expired = OtpLog.Generate(society.Id, residentId, Guid.NewGuid(), "123456", TimeSpan.FromMinutes(10), "Pickup");
        SetPastExpiry(expired);
        var pickup = OtpLog.Generate(society.Id, residentId, package.Id, "654321", TimeSpan.FromMinutes(10), "Pickup");
        delivery = Delivery.Create(society.Id, package.Id, Guid.NewGuid(), residentId, pickup.Id, null, "CounterPickup", DateTime.UtcNow.AddDays(-20), "done");
        delivery.CompleteDelivery();

        var otpLogs = new InMemoryRepository<OtpLog>();
        otpLogs.Seed(expired);
        otpLogs.Seed(pickup);
        var deliveries = new InMemoryRepository<Delivery>();
        deliveries.Seed(delivery);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(package);
        var users = new InMemoryRepository<User>();
        users.Seed(User.Create("platform.admin", ContactInfo.Create("admin@example.com"), Role.Create(RoleType.PlatformAdmin)));
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var audits = new InMemoryRepository<AuditLog>();

        var service = new OtpRetentionPurgeService(
            otpLogs,
            deliveries,
            packages,
            audits,
            users,
            societies,
            new RecordingUnitOfWork(),
            new StaticOptions<OtpRetentionPurgeOptions>(new OtpRetentionPurgeOptions { PostDeliveryGraceDays = 7, BatchSize = 50 }),
            NullLogger<OtpRetentionPurgeService>.Instance);

        var summary = await service.RunAsync(CancellationToken.None);

        Assert.True(summary.DeletedCount >= 2);
        Assert.Empty(otpLogs.Items);
        Assert.Null(delivery.OtpLogId);
        Assert.Contains(audits.Items, log => string.Equals(log.Action, "PickupOtpRetentionPurge", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ResidentPiiPurge_AnonymisesTerminalAndRedactsInFlightPackages()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);
        resident.ApplySoftErasure(societyId);
        var delivered = CreatePackage(societyId, resident.Id, PackageStatus.Delivered, DateTime.UtcNow.AddDays(-2));
        var open = CreatePackage(societyId, resident.Id, PackageStatus.Shelved, DateTime.UtcNow);

        var packages = new InMemoryRepository<Package>();
        packages.Seed(delivered);
        packages.Seed(open);
        var intakes = new InMemoryRepository<PackageIntake>();
        var deliveredIntake = PackageIntake.Create(delivered.Id, Guid.NewGuid(), DateTime.UtcNow, "MATCHED", "raw", 12, "req-1");
        deliveredIntake.RecordLabelScan(null, DateTime.UtcNow, "MATCHED", "raw", 12, "req-1", "AWB", true, "dent", "damage/aged.jpg");
        intakes.Seed(deliveredIntake);
        intakes.Seed(PackageIntake.Create(open.Id, Guid.NewGuid(), DateTime.UtcNow, "MATCHED", "open", 8, "req-2"));
        var images = new InMemoryRepository<PackageImage>();
        images.Seed(PackageImage.Create(delivered.Id, deliveredIntake.Id, "front", "arrival/aged.jpg", "abc", DateTime.UtcNow));
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var photos = new RecordingPhotoStore { ThrowOnDelete = true };

        var service = new ResidentOperationalPiiPurgeService(
            packages,
            intakes,
            new InMemoryRepository<Delivery>(),
            new InMemoryRepository<PackageDeliveryEvidence>(),
            images,
            new InMemoryRepository<PackageReturn>(),
            new InMemoryRepository<PackageReturnImage>(),
            new InMemoryRepository<PackageCustodyHop>(),
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<OtpLog>(),
            new InMemoryRepository<Notification>(),
            new InMemoryRepository<AuthorizedCollector>(),
            new InMemoryRepository<SupportRequest>(),
            new InMemoryRepository<GuestAccess>(),
            new InMemoryRepository<VacationHold>(),
            residents,
            photos,
            new RecordingUnitOfWork(),
            NullLogger<ResidentOperationalPiiPurgeService>.Instance);

        var counts = await service.PurgeResidentAsync(resident.Id, CancellationToken.None);
        await service.PurgePackageIfResidentErasedAsync(open.Id, CancellationToken.None);

        Assert.Equal(1, counts.PackagesAnonymised);
        Assert.Equal(1, counts.PackagesRedactedInFlight);
        Assert.NotNull(delivered.RetentionPurgedAtUtc);
        Assert.Equal("REDACTED", open.RecipientName);
    }

    [Fact]
    public async Task SocietyOffboard_ExportsStartsCoolOffAndWipesAfterCoolOffEnds()
    {
        var society = Society.Create(
            "Wipe Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "wipe@example.com",
            "9800000002");
        var staff = User.Create("staff.wipe", ContactInfo.Create("staff.wipe@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500001");
        var residentUser = User.Create("resident.wipe", ContactInfo.Create("resident.wipe@example.com"), Role.Create(RoleType.Resident));
        var resident = Resident.Create(society.Id, residentUser.Id, "Asha Rao", "9876543211", "B", "202", true, (Uri?)null, true);
        var orphan = CreatePackage(society.Id, null, PackageStatus.Delivered, DateTime.UtcNow.AddDays(-3));
        var hold = VacationHold.Create(society.Id, resident.Id, DateTime.UtcNow, DateTime.UtcNow.AddDays(2), true);

        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var users = new InMemoryRepository<User>();
        users.Seed(staff);
        users.Seed(residentUser);
        var links = new InMemoryRepository<UserSociety>();
        links.Seed(UserSociety.Create(staff.Id, society.Id));
        var packages = new InMemoryRepository<Package>();
        packages.Seed(orphan);
        var audits = new InMemoryRepository<AuditLog>();
        var holds = new InMemoryRepository<VacationHold>();
        holds.Seed(hold);
        var guests = new InMemoryRepository<GuestAccess>();
        guests.Seed(GuestAccess.Create(resident.Id, society.Id, "Guest", "9876500099", DateTime.UtcNow, DateTime.UtcNow.AddDays(1)));
        var support = new InMemoryRepository<SupportRequest>();
        support.Seed(SupportRequest.Create(society.Id, resident.Id, "Missing parcel", "Delivery", "Normal", "Parcel not received", "support@example.com", resident.FullName, resident.PhoneNumber, "B", "202"));

        var photos = new RecordingPhotoStore();
        var pii = new ResidentOperationalPiiPurgeService(
            packages,
            new InMemoryRepository<PackageIntake>(),
            new InMemoryRepository<Delivery>(),
            new InMemoryRepository<PackageDeliveryEvidence>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<PackageReturn>(),
            new InMemoryRepository<PackageReturnImage>(),
            new InMemoryRepository<PackageCustodyHop>(),
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<OtpLog>(),
            new InMemoryRepository<Notification>(),
            new InMemoryRepository<AuthorizedCollector>(),
            support,
            guests,
            holds,
            residents,
            photos,
            new RecordingUnitOfWork(),
            NullLogger<ResidentOperationalPiiPurgeService>.Instance);

        var service = new SocietyOffboardService(
            societies,
            residents,
            users,
            links,
            packages,
            audits,
            new InMemoryRepository<ConsentLog>(),
            new InMemoryRepository<DataSubjectErasureRequest>(),
            new InMemoryRepository<DataSubjectRightsRequest>(),
            support,
            new InMemoryRepository<Notification>(),
            guests,
            holds,
            pii,
            new SocietiesListCache(new MemoryCache(new MemoryCacheOptions())),
            new RecordingUnitOfWork());

        var missing = await service.GetStatusAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.Null(missing);
        Assert.NotNull(await service.GetStatusAsync(society.Id, CancellationToken.None));

        var export = await service.ExportAsync(society.Id, staff.Id, CancellationToken.None);
        Assert.True(export.Succeeded);
        Assert.Contains("Wipe Society", export.Json, StringComparison.Ordinal);

        var badName = await service.StartCoolOffAsync(society.Id, staff.Id, "Wrong", 30, CancellationToken.None);
        Assert.False(badName.Succeeded);

        society.StartCoolOff(staff.Id, 30, DateTime.UtcNow.AddDays(-40));
        var earlyWipe = await service.WipeAsync(society.Id, staff.Id, "Wrong", CancellationToken.None);
        Assert.False(earlyWipe.Succeeded);

        var wiped = await service.WipeAsync(society.Id, staff.Id, "Wipe Society", CancellationToken.None);
        Assert.True(wiped.Succeeded);
        Assert.False(resident.IsActive);
        Assert.NotNull(society.WipedAtUtc);
        Assert.Contains(service.ListAudit(society.Id), row => row.Action.StartsWith("SocietyOffboard", StringComparison.Ordinal));

        var afterWipe = await service.ExportAsync(society.Id, staff.Id, CancellationToken.None);
        Assert.False(afterWipe.Succeeded);
    }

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

    private static void SetPastExpiry(OtpLog log)
    {
        var expiry = (ExpiryTime)Activator.CreateInstance(
            typeof(ExpiryTime),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [DateTime.UtcNow.AddDays(-2)],
            culture: null)!;
        typeof(OtpLog).GetProperty(nameof(OtpLog.Expiry))!.SetValue(log, expiry);
    }

    private sealed class RetentionGraph
    {
        public required DeliveredPackageRetentionService Service { get; init; }
        public required Package Package { get; init; }
        public required InMemoryRepository<Package> Packages { get; init; }
        public required InMemoryRepository<OtpLog> OtpLogs { get; init; }
        public required InMemoryRepository<AuditLog> AuditLogs { get; init; }
        public required RecordingPhotoStore Photos { get; init; }

        public static RetentionGraph Create(PackageStatus status, string action, bool seedUser = true)
        {
            var society = Society.Create(
                "Retention Society",
                Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
                "retention@example.com",
                "9800000003");
            society.ConfigureDeliveredPackageRetention(12, action);
            var residentId = Guid.NewGuid();
            var package = CreatePackage(society.Id, residentId, status, DateTime.UtcNow.AddMonths(-14));
            var delivery = Delivery.Create(society.Id, package.Id, Guid.NewGuid(), residentId, null, null, "CounterPickup", DateTime.UtcNow.AddMonths(-14), "done");
            delivery.CompleteDelivery();
            var intake = PackageIntake.Create(package.Id, Guid.NewGuid(), DateTime.UtcNow.AddMonths(-14), "MATCHED", "ocr", 10, "ret-1");
            intake.RecordLabelScan(null, DateTime.UtcNow.AddMonths(-14), "MATCHED", "ocr", 10, "ret-1", "AWB", true, "tear", "damage/aged.jpg");
            var image = PackageImage.Create(package.Id, intake.Id, "front", "arrival/aged.jpg", "hash", DateTime.UtcNow.AddMonths(-14));
            var evidence = PackageDeliveryEvidence.Create(delivery.Id, package.Id, "Photo", "handover/aged.jpg", "hash", "image/jpeg", 12, DateTime.UtcNow.AddMonths(-14));
            var packageReturn = PackageReturn.Create(package.Id, society.Id, residentId, PackageReturnReason.DamagedInside, "torn");
            var returnImage = PackageReturnImage.Create(packageReturn.Id, "returns/aged.jpg", "hash", "image/jpeg", 12, 0, DateTime.UtcNow.AddMonths(-14));
            var hop = PackageCustodyHop.Create(package.Id, society.Id, "Received", DateTime.UtcNow.AddMonths(-14));
            var slot = DeliverySlot.Create(society.Id, residentId, package.Id, DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(2));
            var otp = OtpLog.Generate(society.Id, residentId, package.Id, "112233", TimeSpan.FromMinutes(15), "Pickup");
            var notification = Notification.Create(
                society.Id,
                residentId,
                package.Id,
                NotificationChannel.Create(ChannelType.SMS, "9876543210"),
                MessageContent.Create("PickupOtp", "Smart Package Hub OTP 112233"));
            var collector = AuthorizedCollector.Create(package.Id, society.Id, residentId, "Ravi", "9876500011", "brother");

            var societies = new InMemoryRepository<Society>();
            societies.Seed(society);
            var packages = new InMemoryRepository<Package>();
            packages.Seed(package);
            var intakes = new InMemoryRepository<PackageIntake>();
            intakes.Seed(intake);
            var deliveries = new InMemoryRepository<Delivery>();
            deliveries.Seed(delivery);
            var evidenceRepo = new InMemoryRepository<PackageDeliveryEvidence>();
            evidenceRepo.Seed(evidence);
            var images = new InMemoryRepository<PackageImage>();
            images.Seed(image);
            var returns = new InMemoryRepository<PackageReturn>();
            returns.Seed(packageReturn);
            var returnImages = new InMemoryRepository<PackageReturnImage>();
            returnImages.Seed(returnImage);
            var hops = new InMemoryRepository<PackageCustodyHop>();
            hops.Seed(hop);
            var slots = new InMemoryRepository<DeliverySlot>();
            slots.Seed(slot);
            var otpLogs = new InMemoryRepository<OtpLog>();
            otpLogs.Seed(otp);
            var notifications = new InMemoryRepository<Notification>();
            notifications.Seed(notification);
            var collectors = new InMemoryRepository<AuthorizedCollector>();
            collectors.Seed(collector);
            var audits = new InMemoryRepository<AuditLog>();
            var users = new InMemoryRepository<User>();
            if (seedUser)
                users.Seed(User.Create("platform.admin", ContactInfo.Create("admin@example.com"), Role.Create(RoleType.PlatformAdmin)));
            var photos = new RecordingPhotoStore();

            var service = new DeliveredPackageRetentionService(
                societies,
                packages,
                intakes,
                deliveries,
                evidenceRepo,
                images,
                returns,
                returnImages,
                hops,
                slots,
                otpLogs,
                notifications,
                collectors,
                audits,
                users,
                photos,
                new RecordingUnitOfWork(),
                new StaticOptions<RetentionPurgeOptions>(new RetentionPurgeOptions
                {
                    BatchSize = 10,
                    DefaultRetentionMonths = 12,
                    DefaultPostRetentionAction = action,
                }),
                NullLogger<DeliveredPackageRetentionService>.Instance);

            return new RetentionGraph
            {
                Service = service,
                Package = package,
                Packages = packages,
                OtpLogs = otpLogs,
                AuditLogs = audits,
                Photos = photos,
            };
        }
    }
}
