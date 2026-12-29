using AutoMapper;
using HubManagement.Application.Analytics.Queries;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.Auth.Commands;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.Courier.Services;
using HubManagement.Application.DeliverySlots.Commands;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.HubResidents.Commands;
using HubManagement.Application.HubResidents.Queries;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.HubUsers.Commands;
using HubManagement.Application.HubUsers.Queries;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.Intake.Queries;
using HubManagement.Application.PackageHub.Commands;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Application.Returns.Commands;
using HubManagement.Application.Returns.DTOs;
using HubManagement.Application.Returns.Queries;
using HubManagement.Application.Societies.Commands;
using HubManagement.Application.Societies.Services;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;
using SmartPackageHub.Domains.Abstractions.Models;
using System.Reflection;

namespace HubManagement.Application.UnitTests;

public sealed class RemainingHandlerCoverageTests
{
    [Fact]
    public async Task PlatformMfa_CoversMissingExpiredAttemptsWrongCodeAndSuccess()
    {
        var sessions = new PlatformAdminSessionStore(new MemoryCache(new MemoryCacheOptions()));
        var users = new InMemoryRepository<User>();
        var links = new InMemoryRepository<UserSociety>();
        var admin = User.Create("desk.admin", ContactInfo.Create("admin@example.com"), Role.Create(RoleType.Admin));
        users.Seed(admin);
        var societyId = Guid.NewGuid();
        links.Seed(UserSociety.Create(admin.Id, societyId));
        var handler = new VerifyPlatformAdminMfaCommandHandler(users, links, sessions, new RecordingUnitOfWork());

        var missing = await handler.Handle(new VerifyPlatformAdminMfaCommand(" ", "123456"), CancellationToken.None);
        Assert.False(missing.Succeeded);

        var expired = await handler.Handle(new VerifyPlatformAdminMfaCommand("missing-token", "123456"), CancellationToken.None);
        Assert.Equal("Verification expired. Sign in again.", expired.Message);

        sessions.SetMfaChallenge("locked", new PlatformAdminMfaChallenge(admin.Id, admin.Username, "admin@example.com", PlatformAdminLoginCommandHandler.HashCode("123456"), 5));
        var locked = await handler.Handle(new VerifyPlatformAdminMfaCommand("locked", "123456"), CancellationToken.None);
        Assert.Equal("Too many attempts. Sign in again.", locked.Message);

        sessions.SetMfaChallenge("wrong", new PlatformAdminMfaChallenge(admin.Id, admin.Username, "admin@example.com", PlatformAdminLoginCommandHandler.HashCode("123456"), 0));
        var wrong = await handler.Handle(new VerifyPlatformAdminMfaCommand("wrong", "000000"), CancellationToken.None);
        Assert.Equal("Invalid verification code.", wrong.Message);

        sessions.SetMfaChallenge("staff", new PlatformAdminMfaChallenge(Guid.NewGuid(), "missing", "none@example.com", PlatformAdminLoginCommandHandler.HashCode("654321"), 0));
        var absent = await handler.Handle(new VerifyPlatformAdminMfaCommand("staff", "654321"), CancellationToken.None);
        Assert.Equal("Admin account not found.", absent.Message);

        sessions.SetMfaChallenge("ok", new PlatformAdminMfaChallenge(admin.Id, admin.Username, "admin@example.com", PlatformAdminLoginCommandHandler.HashCode("123456"), 0));
        var ok = await handler.Handle(new VerifyPlatformAdminMfaCommand("ok", "123456"), CancellationToken.None);
        Assert.True(ok.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(ok.AccessToken));
        Assert.Contains(societyId, ok.SocietyIds!);
    }

    [Fact]
    public async Task MatchResidents_CoversUnitFlatNameTokenAndFuzzy()
    {
        var societyId = Guid.NewGuid();
        var first = Resident.Create(societyId, Guid.NewGuid(), "Rehan Khan", "9876543210", "B", "202", true, (string?)null, true);
        var second = Resident.Create(societyId, Guid.NewGuid(), "Asha Rao", "9876543211", "B", "202", true, (string?)null, true);
        var named = Resident.Create(societyId, Guid.NewGuid(), "Fozia Begum", "9876543212", "C", "303", true, (string?)null, true);
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(first);
        residents.Seed(second);
        residents.Seed(named);
        var handler = new MatchResidentsQueryHandler(Mock.Of<IMapper>(), residents);

        var ambiguous = await handler.Handle(new MatchResidentsQuery("B", "202", null, societyId), CancellationToken.None);
        Assert.Equal("ambiguous", ambiguous.Status);

        var flatOnly = await handler.Handle(new MatchResidentsQuery(null, "303", null, societyId), CancellationToken.None);
        Assert.Equal("matched", flatOnly.Status);

        var byName = await handler.Handle(new MatchResidentsQuery(null, null, "Fozia Begum", societyId), CancellationToken.None);
        Assert.Equal("matched", byName.Status);

        var token = await handler.Handle(new MatchResidentsQuery(null, null, "xx Fozia", societyId), CancellationToken.None);
        Assert.Equal("matched", token.Status);

        var fuzzy = await handler.Handle(new MatchResidentsQuery(null, null, "RehanKhn", societyId), CancellationToken.None);
        Assert.Equal("matched", fuzzy.Status);

        var missing = await handler.Handle(new MatchResidentsQuery(null, null, "zz", societyId), CancellationToken.None);
        Assert.Equal("missing", missing.Status);
    }

    [Fact]
    public async Task CsvImport_CoversAccessSocietyAndParseFailures()
    {
        var society = Society.Create("Import Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var handler = new ImportResidentsFromCsvCommandHandler(
            new InMemoryRepository<Resident>(),
            new InMemoryRepository<User>(),
            societies,
            NullLogger<ImportResidentsFromCsvCommandHandler>.Instance,
            new RecordingUnitOfWork());

        var forbidden = await handler.Handle(new ImportResidentsFromCsvCommand("Staff", [], society.Id, "fullName,phone,towerWing,flatNumber\nA,9,A,1"), CancellationToken.None);
        Assert.True(forbidden.Forbidden);

        var noSociety = await handler.Handle(new ImportResidentsFromCsvCommand("PlatformAdmin", [], null, "x"), CancellationToken.None);
        Assert.Equal("Select a society.", noSociety.Message);

        var unlinked = await handler.Handle(new ImportResidentsFromCsvCommand("Admin", [], society.Id, "x"), CancellationToken.None);
        Assert.Equal("No society is linked to this admin.", unlinked.Message);

        var other = await handler.Handle(new ImportResidentsFromCsvCommand("Admin", [Guid.NewGuid()], society.Id, "x"), CancellationToken.None);
        Assert.Equal("You cannot import residents to that society.", other.Message);

        var missing = await handler.Handle(new ImportResidentsFromCsvCommand("PlatformAdmin", [], Guid.NewGuid(), "fullName,phone,towerWing,flatNumber\nAsha,9876543210,A,101"), CancellationToken.None);
        Assert.Equal("Selected society was not found.", missing.Message);

        var parse = await handler.Handle(new ImportResidentsFromCsvCommand("Admin", [society.Id], null, "nope"), CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(parse.Message));
    }

    [Fact]
    public async Task CreatePackage_CoversValidationPlacementAndSuccess()
    {
        var society = Society.Create("Package Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var staff = User.Create("hub.staff", ContactInfo.Create("staff@example.com"), Role.Create(RoleType.Staff));
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var packages = new InMemoryRepository<Package>();
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var users = new InMemoryRepository<User>();
        users.Seed(staff);
        var handler = new CreatePackageCommandHandler(
            packages,
            residents,
            societies,
            users,
            new InMemoryRepository<UserSociety>(),
            new InMemoryRepository<PackageCustodyHop>(),
            NullLogger<CreatePackageCommandHandler>.Instance,
            new RecordingUnitOfWork());

        var shortTracking = await handler.Handle(new CreatePackageCommand(new CreatePackageRequest { TrackingNumber = "short", Courier = "Delhivery" }), CancellationToken.None);
        Assert.False(shortTracking.Succeeded);

        var missingResident = await handler.Handle(new CreatePackageCommand(new CreatePackageRequest
        {
            TrackingNumber = "DL12345678",
            Courier = "Delhivery",
            ResidentId = Guid.NewGuid(),
            StaffUserId = staff.Id,
        }), CancellationToken.None);
        Assert.False(missingResident.Succeeded);

        var created = await handler.Handle(new CreatePackageCommand(new CreatePackageRequest
        {
            TrackingNumber = "DL12345678",
            Courier = "Delhivery",
            ResidentId = resident.Id,
            StaffUserId = staff.Id,
            RecipientName = "Priya Sharma",
            Tower = "A",
            FlatNumber = "101",
        }), CancellationToken.None);
        Assert.True(created.Succeeded);

        var duplicate = await handler.Handle(new CreatePackageCommand(new CreatePackageRequest
        {
            TrackingNumber = "DL12345678",
            Courier = "Delhivery",
            ResidentId = resident.Id,
            StaffUserId = staff.Id,
        }), CancellationToken.None);
        Assert.True(duplicate.Conflict);
    }

    [Fact]
    public async Task ListReturns_MapsOpenRowsWithPhotosShelvesAndDamage()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var package = CreatePackage(societyId, resident.Id, PackageStatus.Delivered);
        var shelf = Shelf.Create(societyId, "R-01-1", "A", false, 2, ShelfLocation.Create("R", "01", 1), isReturnShelf: true);
        var packageReturn = PackageReturn.Create(package.Id, societyId, resident.Id, PackageReturnReason.NotAsExpected, "Wrong size");
        packageReturn.MarkReceived(Guid.NewGuid());
        packageReturn.AssignReturnShelf(shelf.Id);
        var photo = PackageReturnImage.Create(packageReturn.Id, "returns/1.jpg", "abc", "image/jpeg", 12, 0, DateTime.UtcNow);
        var intake = PackageIntake.Create(package.Id, Guid.NewGuid(), DateTime.UtcNow, "MATCHED", "label", 8, "req-1");
        intake.RecordLabelScan(null, DateTime.UtcNow, "MATCHED", "label", 8, "req-1", package.CourierAwb, true, "dent", "damage/1.jpg");

        var returns = new InMemoryRepository<PackageReturn>();
        returns.Seed(packageReturn);
        var images = new InMemoryRepository<PackageReturnImage>();
        images.Seed(photo);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(package);
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var shelves = new InMemoryRepository<Shelf>();
        shelves.Seed(shelf);
        var intakes = new InMemoryRepository<PackageIntake>();
        intakes.Seed(intake);

        var handler = new ListSocietyPackageReturnsQueryHandler(Mock.Of<IMapper>(), returns, images, packages, residents, shelves, intakes);
        var rows = await handler.Handle(new ListSocietyPackageReturnsQuery(societyId), CancellationToken.None);
        var all = await handler.Handle(new ListSocietyPackageReturnsQuery(societyId, false), CancellationToken.None);
        Assert.Single(rows);
        Assert.Single(all);
        Assert.True(rows[0].HasHubIntakeDamage);
    }

    [Fact]
    public async Task SupportQueue_ListsRightsAndUpdatesTickets()
    {
        var society = Society.Create("Queue Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var ticket = SupportRequest.Create(society.Id, resident.Id, "Pickup delay", "Delivery", "Normal", "Package is still waiting.", "support@example.com", resident.FullName, resident.PhoneNumber, "A", "101");
        var rights = DataSubjectRightsRequest.Create(resident.Id, society.Id, DataSubjectRightsRequest.TypeAccess, 30, requestedAtUtc: DateTime.UtcNow.AddDays(-10));
        var tickets = new InMemoryRepository<SupportRequest>();
        tickets.Seed(ticket);
        var rightsRepo = new InMemoryRepository<DataSubjectRightsRequest>();
        rightsRepo.Seed(rights);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var audits = new InMemoryRepository<AuditLog>();
        var sla = new SupportTicketSlaService(rightsRepo, Options.Create(new DataRightsOptions()));
        var queue = new AdminSupportQueueService(tickets, rightsRepo, societies, residents, audits, sla, new RecordingUnitOfWork());

        var all = await queue.ListAsync(null, null, CancellationToken.None);
        var scoped = await queue.ListAsync([society.Id], society.Id, CancellationToken.None);
        var denied = await queue.ListAsync([Guid.NewGuid()], society.Id, CancellationToken.None);
        Assert.Equal(2, all.Count);
        Assert.Equal(2, scoped.Count);
        Assert.Empty(denied);

        var missing = await queue.RecordFirstResponseAsync(Guid.NewGuid(), Guid.NewGuid(), null, CancellationToken.None);
        Assert.False(missing.Found);
        var forbidden = await queue.ResolveAsync(ticket.Id, Guid.NewGuid(), [Guid.NewGuid()], CancellationToken.None);
        Assert.False(forbidden.Succeeded);
        var first = await queue.RecordFirstResponseAsync(ticket.Id, Guid.NewGuid(), [society.Id], CancellationToken.None);
        var resolved = await queue.ResolveAsync(ticket.Id, Guid.NewGuid(), null, CancellationToken.None);
        Assert.True(first.Succeeded);
        Assert.True(resolved.Succeeded);
        var again = await queue.ResolveAsync(ticket.Id, Guid.NewGuid(), null, CancellationToken.None);
        Assert.True(again.Succeeded);
    }

    [Fact]
    public void CourierAccessHelpersAndLabelText_CoverRemainingBranches()
    {
        var societyId = Guid.NewGuid();
        Assert.True(CourierAdminAccess.CanAccessSociety("PlatformAdmin", [], societyId));
        Assert.False(CourierAdminAccess.CanAccessSociety("Admin", [], societyId));
        Assert.True(CourierAdminAccess.TryResolveSocietyFilter("Admin", [], null).Forbidden);
        Assert.True(CourierAdminAccess.TryResolveSocietyFilter("Admin", [societyId], Guid.NewGuid()).Forbidden);
        Assert.Equal(societyId, CourierAdminAccess.TryResolveSocietyFilter("Admin", [societyId], null).FilterSocietyId);
        Assert.True(CourierAdminAccess.TryResolveSocietyWrite("PlatformAdmin", [], null).BadRequest);
        Assert.Equal(societyId, CourierAdminAccess.TryResolveSocietyWrite("PlatformAdmin", [], societyId).SocietyId);
        Assert.True(CourierAdminAccess.TryResolveSocietyWrite("Admin", [], societyId).Forbidden);
        Assert.True(CourierAdminAccess.TryResolveSocietyWrite("Admin", [societyId], Guid.NewGuid()).Forbidden);
        Assert.Equal(societyId, CourierAdminAccess.TryResolveSocietyWrite("Admin", [societyId], null).SocietyId);

        string? tower = null;
        string? flat = "B-202";
        IntakeText.SplitUnit(ref tower, ref flat);
        Assert.Equal("B", tower);
        Assert.Equal("202", flat);
        Assert.Equal("abcd", IntakeText.Clean("  abcdef  ", 4));
        Assert.Equal("kept", IntakeText.First(null, " ", "kept"));

        var truncated = LabelTextParser.Parse(new string('x', 8100) + " Tower North Flat No 1101 Deliver to Asha Rao");
        Assert.Null(truncated.Courier);
        Assert.Equal("N", LabelTextParser.CleanTower("NORTH"));
        Assert.Equal("S", LabelTextParser.CleanTower("SOUTH"));
        Assert.Equal("E", LabelTextParser.CleanTower("EAST"));
        Assert.Equal("W", LabelTextParser.CleanTower("WEST"));
        Assert.Equal("NE", LabelTextParser.CleanTower("NORTHEAST"));
        Assert.Equal("NW", LabelTextParser.CleanTower("NORTHWEST"));
        Assert.Equal("SE", LabelTextParser.CleanTower("SOUTHEAST"));
        Assert.Equal("SW", LabelTextParser.CleanTower("SOUTHWEST"));
        Assert.Equal("3", LabelTextParser.CleanTower("T3"));
        Assert.Null(LabelTextParser.CleanTower(" "));
        Assert.Equal("202", LabelTextParser.CleanFlat("B202"));
        Assert.Equal("G01", LabelTextParser.CleanFlat("G01"));
        Assert.Equal("12A", LabelTextParser.CleanFlat("12A"));
        Assert.Null(LabelTextParser.CleanFlat(" "));
        var unit = LabelTextParser.Parse("A-1204 Amazon tracking");
        Assert.Equal("1204", unit.FlatNumber);
        var flatThen = LabelTextParser.Parse("Flat 303 Tower C");
        Assert.Equal("C", flatThen.Tower);
        Assert.Equal("303", flatThen.FlatNumber);
    }

    [Fact]
    public async Task UsersAndDeletes_CoverAuthorizationAndMissingRows()
    {
        var society = Society.Create("User Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var staff = User.Create("edit.staff", ContactInfo.Create("edit@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500011");
        staff.LinkToSociety(society.Id);
        var users = new InMemoryRepository<User>();
        users.Seed(staff);
        var residents = new InMemoryRepository<Resident>();
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var links = new InMemoryRepository<UserSociety>();
        links.Seed(UserSociety.Create(staff.Id, society.Id));
        var uow = new RecordingUnitOfWork();
        var update = new UpdateUserCommandHandler(users, residents, societies, links, NullLogger<UpdateUserCommandHandler>.Instance, uow);

        var missing = await update.Handle(new UpdateUserCommand(Guid.NewGuid(), null, null, null, null, null, CallerRole: "PlatformAdmin"), CancellationToken.None);
        Assert.False(missing.Found);
        var noRole = await update.Handle(new UpdateUserCommand(staff.Id, null, null, null, null, null, CallerRole: "Staff"), CancellationToken.None);
        Assert.True(noRole.Forbidden);
        var badEmail = await update.Handle(new UpdateUserCommand(staff.Id, null, "not-an-email", null, null, null, SocietyId: society.Id, CallerRole: "PlatformAdmin"), CancellationToken.None);
        Assert.Equal("Enter a valid email address.", badEmail.Message);
        var badStatus = await update.Handle(new UpdateUserCommand(staff.Id, null, null, null, null, "Paused", SocietyId: society.Id, CallerRole: "PlatformAdmin"), CancellationToken.None);
        Assert.Equal("Status must be Active or Not Active.", badStatus.Message);
        var badPhone = await update.Handle(new UpdateUserCommand(staff.Id, null, null, null, null, null, "123", SocietyId: society.Id, CallerRole: "PlatformAdmin"), CancellationToken.None);
        Assert.Contains("mobile", badPhone.Message, StringComparison.OrdinalIgnoreCase);
        var promote = await update.Handle(new UpdateUserCommand(staff.Id, null, null, null, true, null, CallerRole: "Admin", CallerSocietyIds: [society.Id]), CancellationToken.None);
        Assert.True(promote.Forbidden);
        var updated = await update.Handle(new UpdateUserCommand(staff.Id, null, "edit2@example.com", "Staff", null, "Active", "9876500011", SocietyId: society.Id, CallerRole: "PlatformAdmin"), CancellationToken.None);
        Assert.True(updated.Succeeded);

        var invite = new InviteUserCommandHandler(users, residents, societies, links, NullLogger<InviteUserCommandHandler>.Instance, uow);
        var badInviteRole = await invite.Handle(new InviteUserCommand("PlatformAdmin", [], "new.user", "new@example.com", "9876500022", "Courier", "Staff@123", society.Id), CancellationToken.None);
        Assert.False(badInviteRole.Succeeded);
        var noInviteSociety = await invite.Handle(new InviteUserCommand("PlatformAdmin", [], "new.user", "new@example.com", "9876500022", "Staff", "Staff@123", null), CancellationToken.None);
        Assert.Equal("Select a society.", noInviteSociety.Message);
        var staffInvite = await invite.Handle(new InviteUserCommand("Staff", [society.Id], "new.user", "new@example.com", "9876500022", "Staff", "Staff@123", society.Id), CancellationToken.None);
        Assert.True(staffInvite.Forbidden);
        var adminInvite = await invite.Handle(new InviteUserCommand("Admin", [society.Id], "new.user", "new@example.com", "9876500022", "Admin", "Staff@123", society.Id), CancellationToken.None);
        Assert.True(adminInvite.Forbidden);
        var shortInvite = await invite.Handle(new InviteUserCommand("PlatformAdmin", [], "n", "new@example.com", "9876500022", "Staff", "123", society.Id), CancellationToken.None);
        Assert.False(shortInvite.Succeeded);
        var invited = await invite.Handle(new InviteUserCommand("PlatformAdmin", [], "fresh.staff", "fresh@example.com", "9876500033", "Staff", "Staff@123", society.Id), CancellationToken.None);
        Assert.True(invited.Succeeded);

        var availability = new CheckUserAvailabilityQueryHandler(Mock.Of<IMapper>(), users, residents);
        Assert.True((await availability.Handle(new CheckUserAvailabilityQuery("Staff", "username", "x", null), CancellationToken.None)).Forbidden);
        Assert.True((await availability.Handle(new CheckUserAvailabilityQuery("Admin", "username", "", null), CancellationToken.None)).Available);
        Assert.False((await availability.Handle(new CheckUserAvailabilityQuery("Admin", "role", "x", null), CancellationToken.None)).Succeeded);
        Assert.False((await availability.Handle(new CheckUserAvailabilityQuery("Admin", "username", "edit.staff", null), CancellationToken.None)).Available);
        Assert.False((await availability.Handle(new CheckUserAvailabilityQuery("Admin", "email", "edit2@example.com", null), CancellationToken.None)).Available);
        residents.Seed(Resident.Create(society.Id, Guid.NewGuid(), "Other", "9876500099", "A", "202", true, (string?)null, true));
        Assert.False((await availability.Handle(new CheckUserAvailabilityQuery("Admin", "phone", "9876500099", null), CancellationToken.None)).Available);

        var deleteUser = new DeleteUserCommandHandler(users, NullLogger<DeleteUserCommandHandler>.Instance, uow);
        Assert.False((await deleteUser.Handle(new DeleteUserCommand(Guid.NewGuid()), CancellationToken.None)).Found);
        Assert.True((await deleteUser.Handle(new DeleteUserCommand(staff.Id), CancellationToken.None)).Found);

        var cache = new SocietiesListCache(new MemoryCache(new MemoryCacheOptions()));
        var deleteSociety = new DeleteSocietyCommandHandler(societies, cache, NullLogger<DeleteSocietyCommandHandler>.Instance, uow);
        Assert.False((await deleteSociety.Handle(new DeleteSocietyCommand(Guid.NewGuid()), CancellationToken.None)).Found);
        Assert.True((await deleteSociety.Handle(new DeleteSocietyCommand(society.Id), CancellationToken.None)).Found);
    }

    [Fact]
    public async Task RightsRemindersAndSlots_CoverGuardBranches()
    {
        var society = Society.Create("Rights Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        society.ConfigureOverdueAndReminderPolicies(1, new TimeOnly(0, 0), "Not/AZone");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var overdue = DataSubjectRightsRequest.Create(resident.Id, society.Id, DataSubjectRightsRequest.TypeCorrection, 1, requestedAtUtc: DateTime.UtcNow.AddDays(-20), acknowledgeDueAtUtc: DateTime.UtcNow.AddDays(-18));
        var rights = new InMemoryRepository<DataSubjectRightsRequest>();
        rights.Seed(overdue);
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);

        var overdueHandler = new ListOverdueDataRightsRequestsQueryHandler(rights, residents, societies, Options.Create(new DataRightsOptions { SlaDays = 1 }));
        var denied = await overdueHandler.Handle(new ListOverdueDataRightsRequestsQuery(null, "Staff", []), CancellationToken.None);
        Assert.True(denied.Forbidden);
        var outside = await overdueHandler.Handle(new ListOverdueDataRightsRequestsQuery(society.Id, "Admin", [Guid.NewGuid()]), CancellationToken.None);
        Assert.True(outside.Forbidden);
        var listed = await overdueHandler.Handle(new ListOverdueDataRightsRequestsQuery(society.Id, "PlatformAdmin", []), CancellationToken.None);
        Assert.True(listed.Succeeded);
        var scoped = await overdueHandler.Handle(new ListOverdueDataRightsRequestsQuery(null, "Admin", [society.Id]), CancellationToken.None);
        Assert.True(scoped.Succeeded);

        var erasure = new ListSocietyErasureRequestsQueryHandler(new InMemoryRepository<DataSubjectErasureRequest>(), residents);
        Assert.True((await erasure.Handle(new ListSocietyErasureRequestsQuery(society.Id, "Staff", []), CancellationToken.None)).Forbidden);
        Assert.True((await erasure.Handle(new ListSocietyErasureRequestsQuery(society.Id, "Admin", []), CancellationToken.None)).Forbidden);
        Assert.True((await erasure.Handle(new ListSocietyErasureRequestsQuery(society.Id, "Admin", [society.Id], "Open"), CancellationToken.None)).Succeeded);

        var waiting = CreatePackage(society.Id, resident.Id, PackageStatus.Received);
        waiting.AssignShelf(Guid.NewGuid());
        waiting.ShelfPackage();
        typeof(Package).GetProperty(nameof(Package.ShelfAssignedAtUtc))!.SetValue(waiting, DateTime.UtcNow.AddHours(-30));
        var packages = new InMemoryRepository<Package>();
        packages.Seed(waiting);
        var reminders = new GetResidentDueOverdueRemindersQueryHandler(packages, societies, NullLogger<GetResidentDueOverdueRemindersQueryHandler>.Instance);
        var due = await reminders.Handle(new GetResidentDueOverdueRemindersQuery(resident.Id), CancellationToken.None);
        Assert.Contains(waiting.Id, due.PackageIds);
        var empty = await reminders.Handle(new GetResidentDueOverdueRemindersQuery(Guid.NewGuid()), CancellationToken.None);
        Assert.Empty(empty.PackageIds);

        var correction = new ApplyMyCorrectionCommandHandler(rights, residents, new InMemoryRepository<User>(), new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), new RecordingUnitOfWork()), new RecordingUnitOfWork());
        Assert.True((await correction.Handle(new ApplyMyCorrectionCommand(resident.Id, Guid.NewGuid(), null, null, null, null), CancellationToken.None)).NotFound);
        Assert.True((await correction.Handle(new ApplyMyCorrectionCommand(Guid.NewGuid(), overdue.Id, null, null, null, null), CancellationToken.None)).Forbidden);

        var slotPackages = new InMemoryRepository<Package>();
        var shelved = CreatePackage(society.Id, resident.Id, PackageStatus.Received);
        shelved.AssignShelf(Guid.NewGuid());
        shelved.ShelfPackage();
        slotPackages.Seed(shelved);
        var slotResidents = new InMemoryRepository<Resident>();
        slotResidents.Seed(resident);
        var book = new BookDeliverySlotCommandHandler(
            slotPackages,
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<SocietyDeliverySlotWindow>(),
            slotResidents,
            new InMemoryRepository<VacationHold>(),
            societies,
            NullLogger<BookDeliverySlotCommandHandler>.Instance,
            new RecordingUnitOfWork());
        var missingPackage = await book.Handle(new BookDeliverySlotCommand(new BookDeliverySlotRequest { PackageId = Guid.NewGuid(), SocietyId = society.Id, ResidentId = resident.Id }), CancellationToken.None);
        Assert.False(missingPackage.Found);
        var pickup = await book.Handle(new BookDeliverySlotCommand(new BookDeliverySlotRequest
        {
            PackageId = shelved.Id,
            SocietyId = society.Id,
            ResidentId = resident.Id,
            PreferredDeliveryMethod = "CounterPickup",
        }), CancellationToken.None);
        Assert.True(pickup.Succeeded);
        var past = await book.Handle(new BookDeliverySlotCommand(new BookDeliverySlotRequest
        {
            PackageId = shelved.Id,
            SocietyId = society.Id,
            ResidentId = resident.Id,
            WindowStart = DateTime.UtcNow.Date.AddDays(-2).AddHours(9),
            WindowEnd = DateTime.UtcNow.Date.AddDays(-2).AddHours(12),
            PreferredDeliveryMethod = "DoorDelivery",
        }), CancellationToken.None);
        Assert.False(past.Succeeded);
        var invalid = await book.Handle(new BookDeliverySlotCommand(new BookDeliverySlotRequest
        {
            PackageId = shelved.Id,
            SocietyId = society.Id,
            ResidentId = resident.Id,
            WindowStart = DateTime.UtcNow.Date.AddDays(2).AddHours(1),
            WindowEnd = DateTime.UtcNow.Date.AddDays(2).AddHours(2),
        }), CancellationToken.None);
        Assert.False(invalid.Succeeded);
    }

    [Fact]
    public async Task ShelfAndReturnHandlers_CoverCodMismatchAndMissingSlots()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        var pending = Package.Create(societyId, resident.Id, null, Guid.NewGuid(), "DLCOD0001", PackageDimensions.Create(1, 1, 1, 1), "Delhivery", "DLCOD0001", "Priya Sharma", "A", "101", PackageStatus.Received, DateTime.UtcNow, isCod: true, codAmount: 100);
        var packages = new InMemoryRepository<Package>();
        packages.Seed(pending);
        var flags = new Mock<IFeatureFlags>();
        flags.SetupGet(item => item.CashOnDelivery).Returns(true);
        var assign = CreateAssignShelf(packages, flags.Object);
        var blocked = await assign.Handle(new AssignShelfCommand(pending.Id, "A-01-1"), CancellationToken.None);
        Assert.Contains("approval", blocked.Message, StringComparison.OrdinalIgnoreCase);
        pending.RejectCod();
        var rejected = await assign.Handle(new AssignShelfCommand(pending.Id, "A-01-1"), CancellationToken.None);
        Assert.Contains("rejected", rejected.Message, StringComparison.OrdinalIgnoreCase);

        var received = CreatePackage(societyId, resident.Id, PackageStatus.Received);
        packages.Seed(received);
        var returnShelf = Shelf.Create(societyId, "R-01-1", "A", false, 1, ShelfLocation.Create("R", "01", 1), isReturnShelf: true);
        var otherTower = Shelf.Create(societyId, "B-01-1", "B", false, 1, ShelfLocation.Create("B", "01", 1));
        var shelves = new InMemoryRepository<Shelf>();
        shelves.Seed(returnShelf);
        shelves.Seed(otherTower);
        var slotted = CreateAssignShelf(packages, flags.Object, shelves);
        var returnBlocked = await slotted.Handle(new AssignShelfCommand(received.Id, "R-01-1"), CancellationToken.None);
        Assert.Contains("return shelf", returnBlocked.Message, StringComparison.OrdinalIgnoreCase);
        var towerBlocked = await slotted.Handle(new AssignShelfCommand(received.Id, "B-01-1"), CancellationToken.None);
        Assert.Contains("tower", towerBlocked.Message, StringComparison.OrdinalIgnoreCase);
        var missingPackage = await slotted.Handle(new AssignShelfCommand(Guid.NewGuid(), "A-01-1"), CancellationToken.None);
        Assert.False(missingPackage.Found);

        var dispatched = CreatePackage(societyId, resident.Id, PackageStatus.Received);
        dispatched.AssignShelf(otherTower.Id);
        dispatched.ShelfPackage();
        dispatched.DispatchPackage();
        var reshelvePackages = new InMemoryRepository<Package>();
        reshelvePackages.Seed(dispatched);
        var reshelve = new ReShelveAfterFailedDeliveryCommandHandler(
            reshelvePackages,
            shelves,
            new InMemoryRepository<PackageCustodyHop>(),
            new InMemoryRepository<User>(),
            NullLogger<ReShelveAfterFailedDeliveryCommandHandler>.Instance,
            new RecordingUnitOfWork());
        Assert.False((await reshelve.Handle(new ReShelveAfterFailedDeliveryCommand(Guid.NewGuid(), [societyId]), CancellationToken.None)).Found);
        Assert.True((await reshelve.Handle(new ReShelveAfterFailedDeliveryCommand(dispatched.Id, [Guid.NewGuid()]), CancellationToken.None)).Forbidden);
        var wrongShelf = await reshelve.Handle(new ReShelveAfterFailedDeliveryCommand(dispatched.Id, [societyId], new ReShelveAfterFailedDeliveryRequest { ShelfCode = "R-01-1" }), CancellationToken.None);
        Assert.Contains("return shelf", wrongShelf.Message, StringComparison.OrdinalIgnoreCase);
        var missingShelf = await reshelve.Handle(new ReShelveAfterFailedDeliveryCommand(dispatched.Id, [societyId], new ReShelveAfterFailedDeliveryRequest { ShelfCode = "Z-99-9" }), CancellationToken.None);
        Assert.Contains("not found", missingShelf.Message, StringComparison.OrdinalIgnoreCase);

        var packageReturn = PackageReturn.Create(dispatched.Id, societyId, resident.Id, PackageReturnReason.NotAsExpected, "Box torn");
        var returns = new InMemoryRepository<PackageReturn>();
        returns.Seed(packageReturn);
        var assignReturn = new AssignPackageReturnShelfCommandHandler(
            returns,
            new InMemoryRepository<PackageReturnImage>(),
            reshelvePackages,
            shelves,
            new InMemoryRepository<Resident>(),
            new InMemoryRepository<AuditLog>(),
            NullLogger<AssignPackageReturnShelfCommandHandler>.Instance,
            new RecordingUnitOfWork());
        Assert.False((await assignReturn.Handle(new AssignPackageReturnShelfCommand(packageReturn.Id, Guid.Empty, [societyId]), CancellationToken.None)).Succeeded);
        Assert.False((await assignReturn.Handle(new AssignPackageReturnShelfCommand(Guid.NewGuid(), Guid.NewGuid(), [societyId]), CancellationToken.None)).Found);
        var notReceived = await assignReturn.Handle(new AssignPackageReturnShelfCommand(packageReturn.Id, Guid.NewGuid(), [societyId]), CancellationToken.None);
        Assert.True(notReceived.Conflict);
        packageReturn.MarkReceived(Guid.NewGuid());
        var intakeShelf = await assignReturn.Handle(new AssignPackageReturnShelfCommand(packageReturn.Id, Guid.NewGuid(), [societyId], new AssignPackageReturnShelfRequest { ShelfCode = "B-01-1" }), CancellationToken.None);
        Assert.Contains("intake shelf", intakeShelf.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuditExportHelpersAndWindows_CoverLegacyRowsAndValidation()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var society = Society.Create("Export Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var residentId = Guid.NewGuid();
        var receivedAt = DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(8, 0)), DateTimeKind.Utc);
        var legacy = CreatePackage(society.Id, residentId, PackageStatus.Received, receivedAt);
        legacy.AssignShelf(Guid.NewGuid());
        legacy.ShelfPackage();
        legacy.DispatchPackage();
        legacy.DeliverPackage();
        var delivery = Delivery.Create(society.Id, legacy.Id, Guid.NewGuid(), residentId, null, null, "CounterPickup", receivedAt.AddHours(2), "done");
        delivery.CompleteDelivery();
        var packages = new InMemoryRepository<Package>();
        packages.Seed(legacy);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var deliveries = new InMemoryRepository<Delivery>();
        deliveries.Seed(delivery);
        var export = new ExportAuditTrailQueryHandler(Mock.Of<IMapper>(), packages, societies, deliveries, new InMemoryRepository<PackageCustodyHop>());
        var csv = await export.Handle(new ExportAuditTrailQuery(society.Id, null, null, day.AddDays(-1), day), CancellationToken.None);
        Assert.Contains("received at", csv.CsvContent, StringComparison.Ordinal);
        Assert.Contains("shelved", csv.CsvContent, StringComparison.Ordinal);
        Assert.Contains("delivered", csv.CsvContent, StringComparison.Ordinal);

        Assert.Equal(0, AnalyticsMetricsCalculator.CountPendingOpenBefore([], new Dictionary<Guid, DateTime>(), DateTime.UtcNow));
        var open = CreatePackage(society.Id, residentId, PackageStatus.Shelved, receivedAt);
        Assert.Equal(1, AnalyticsMetricsCalculator.CountPendingOpenBefore([open], new Dictionary<Guid, DateTime>(), receivedAt.AddDays(1)));
        Assert.Equal(0, AnalyticsMetricsCalculator.MemberPickupRateOfReceivedPercent([], new Dictionary<Guid, DateTime>(), receivedAt, receivedAt.AddDays(1)));
        Assert.Equal(100, AnalyticsMetricsCalculator.MemberPickupRateOfReceivedPercent([legacy], new Dictionary<Guid, DateTime> { [legacy.Id] = receivedAt.AddHours(2) }, receivedAt.AddHours(-1), receivedAt.AddHours(3)));

        var tickets = new ResidentDataExportTicketStore();
        var ticket = tickets.Issue(Guid.NewGuid(), "export.csv", "text/csv", [1, 2, 3]);
        Assert.False(tickets.TryRedeem(null, ticket.ActorUserId, out _));
        Assert.False(tickets.TryRedeem("missing", ticket.ActorUserId, out _));
        Assert.False(tickets.TryRedeem(ticket.Token, Guid.NewGuid(), out _));
        Assert.True(tickets.TryRedeem(ticket.Token, ticket.ActorUserId, out var redeemed));
        Assert.NotNull(redeemed);

        Assert.Null(SensitiveAuditWriter.Sanitize(null));
        Assert.Null(SensitiveAuditWriter.Sanitize(" "));
        Assert.Null(SensitiveAuditWriter.Sanitize("{"));
        Assert.Null(SensitiveAuditWriter.Sanitize(new { otp = "123456" }));
        var sanitized = SensitiveAuditWriter.Sanitize("""{"note":"ok","items":[{"token":"secret","keep":"yes"}]}""");
        Assert.Contains("keep", sanitized, StringComparison.Ordinal);
        var writer = new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), new RecordingUnitOfWork());
        writer.Stage(Guid.Empty, Guid.NewGuid(), "Package", Guid.NewGuid(), "x");
        writer.Stage(Guid.NewGuid(), Guid.NewGuid(), " ", Guid.NewGuid(), "x");
        await writer.WriteAsync(society.Id, Guid.NewGuid(), "Package", legacy.Id, "Viewed", new { note = "ok", password = "nope" }, CancellationToken.None);

        var windows = new ReplaceSocietyDeliverySlotWindowsCommandHandler(societies, new InMemoryRepository<SocietyDeliverySlotWindow>(), new RecordingUnitOfWork());
        Assert.False((await windows.Handle(new ReplaceSocietyDeliverySlotWindowsCommand(society.Id, "Staff", [], new ReplaceSocietyDeliverySlotWindowsRequest()), CancellationToken.None)).Succeeded);
        Assert.False((await windows.Handle(new ReplaceSocietyDeliverySlotWindowsCommand(Guid.NewGuid(), "PlatformAdmin", [], new ReplaceSocietyDeliverySlotWindowsRequest()), CancellationToken.None)).Found);
        Assert.Equal("Add at least one delivery window.", (await windows.Handle(WindowCommand(society.Id, []), CancellationToken.None)).Message);
        Assert.Contains("active", (await windows.Handle(WindowCommand(society.Id, [Window("09:00", "12:00", "Morning", false, false)]), CancellationToken.None)).Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("default", (await windows.Handle(WindowCommand(society.Id, [Window("09:00", "12:00", "Morning", true, false)]), CancellationToken.None)).Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Invalid time", (await windows.Handle(WindowCommand(society.Id, [Window("bad", "12:00", "Morning", true, true)]), CancellationToken.None)).Message, StringComparison.Ordinal);
        Assert.Contains("before end", (await windows.Handle(WindowCommand(society.Id, [Window("12:00", "09:00", "Morning", true, true)]), CancellationToken.None)).Message, StringComparison.Ordinal);
        Assert.Contains("Capacity", (await windows.Handle(WindowCommand(society.Id, [Window("09:00", "12:00", "Morning", true, true, 0)]), CancellationToken.None)).Message, StringComparison.Ordinal);
        Assert.Contains("label", (await windows.Handle(WindowCommand(society.Id, [Window("09:00", "12:00", " ", true, true)]), CancellationToken.None)).Message, StringComparison.OrdinalIgnoreCase);
        var overlap = await windows.Handle(WindowCommand(society.Id, [Window("09:00", "12:00", "Morning", true, true), Window("11:00", "14:00", "Midday", true, false)]), CancellationToken.None);
        Assert.Contains("overlap", overlap.Message, StringComparison.OrdinalIgnoreCase);
        var saved = await windows.Handle(WindowCommand(society.Id, [Window("09:00:00", "12:00", "Morning", true, true)]), CancellationToken.None);
        Assert.True(saved.Succeeded);
    }

    [Fact]
    public async Task SchedulesEvidenceProvisionerAndCsv_CoverRemainingHelpers()
    {
        var zone = TimeZoneInfo.Utc;
        var before = CollectionReminderSchedule.LatestSlotUtc(new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc), new TimeOnly(10, 0), zone);
        var after = CollectionReminderSchedule.LatestSlotUtc(new DateTime(2026, 12, 21, 11, 0, 0, DateTimeKind.Utc), new TimeOnly(10, 0), zone);
        Assert.True(before < after);
        Assert.False(CollectionReminderSchedule.IsDue(DateTime.UtcNow, 24, null, DateTime.UtcNow));
        Assert.True(CollectionReminderSchedule.IsDue(DateTime.UtcNow.AddHours(-30), 24, null, DateTime.UtcNow));
        Assert.False(CollectionReminderSchedule.IsDue(DateTime.UtcNow.AddHours(-30), 24, DateTime.UtcNow, DateTime.UtcNow.AddHours(-1)));

        var weekend = SupportSlaClock.AddBusinessHours(new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc), 2, "Not/AZone");
        Assert.True(weekend > new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2026, 12, 21, 4, 0, 0, DateTimeKind.Utc), SupportSlaClock.AddBusinessHours(new DateTime(2026, 12, 21, 4, 0, 0, DateTimeKind.Utc), 0, "Asia/Kolkata"));
        var afterClose = SupportSlaClock.AddBusinessHours(new DateTime(2026, 12, 21, 14, 0, 0, DateTimeKind.Utc), 9, "Asia/Kolkata");
        Assert.True(afterClose > new DateTime(2026, 12, 21, 14, 0, 0, DateTimeKind.Utc));

        Assert.Null(DeliveryEvidenceSaver.ValidateBase64(null, "Photo"));
        Assert.Contains("base64", DeliveryEvidenceSaver.ValidateBase64("%%%", "Photo"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("5 MB", DeliveryEvidenceSaver.ValidateBase64(Convert.ToBase64String(new byte[5_000_001]), "Photo"), StringComparison.Ordinal);
        Assert.Equal("abc", DeliveryEvidenceSaver.StripDataUrl("data:image/jpeg;base64,abc"));

        var returns = new InMemoryRepository<PackageReturn>();
        var packageId = Guid.NewGuid();
        var residentId = Guid.NewGuid();
        Assert.Null(ResidentReturnRequestBuilder.FindForPackage(returns, packageId, residentId));
        var closed = PackageReturn.Create(packageId, Guid.NewGuid(), residentId, PackageReturnReason.Other, "note");
        closed.Close();
        var open = PackageReturn.Create(packageId, closed.SocietyId, residentId, PackageReturnReason.NotAsExpected, "dent");
        returns.Seed(closed);
        returns.Seed(open);
        Assert.Equal(open.Id, ResidentReturnRequestBuilder.FindForPackage(returns, packageId, residentId)!.Id);
        Assert.Equal(open.Id, ResidentReturnRequestBuilder.FindForPackage(returns, packageId, residentId, preferOpen: false)!.Id);

        var society = Society.Create("Policy Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (string?)null, true);
        Assert.False(ErasureApprovalPolicy.Evaluate(resident, society, DataSubjectErasureRequest.OriginRetentionPurge).RequiresSocietyApproval);
        society.MarkOffboarded();
        Assert.False(ErasureApprovalPolicy.Evaluate(resident, society, "Resident").RequiresSocietyApproval);
        var live = Society.Create("Live Society", Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")), "ops@example.com", "9800000001");
        resident.UpdateAdminManagedDetails("Priya Sharma", "9876543210", "A", "101", false, live.Id);
        Assert.False(ErasureApprovalPolicy.Evaluate(resident, live, "Resident").RequiresSocietyApproval);
        var active = Resident.Create(live.Id, Guid.NewGuid(), "Asha Rao", "9876543211", "A", "102", true, (string?)null, true);
        Assert.True(ErasureApprovalPolicy.Evaluate(active, live, "Resident").RequiresSocietyApproval);

        var describe = typeof(ResidentProvisioner).GetMethod("DescribeDbFailure", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(describe);
        Assert.Contains("missing", InvokeDescribe(describe!, new DbUpdateException("save", new InvalidOperationException("ConsentLogs does not exist 42P01"))), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("society", InvokeDescribe(describe!, new DbUpdateException("save", new InvalidOperationException("foreign key 23503"))), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("already exists", InvokeDescribe(describe!, new DbUpdateException("save", new InvalidOperationException("duplicate 23505"))), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Could not save the new resident account.", InvokeDescribe(describe!, new DbUpdateException("")));
        Assert.Equal("plain failure", InvokeDescribe(describe!, new DbUpdateException("save", new InvalidOperationException("plain failure"))));

        var blankLines = ResidentCsvParser.Parse("\n\n");
        Assert.Equal("CSV file is empty.", blankLines.Error);
        var headerOnly = ResidentCsvParser.Parse("fullName,phone,towerWing,flatNumber\n");
        Assert.Equal("CSV has a header but no data rows.", headerOnly.Error);
        var quoted = ResidentCsvParser.Parse("fullName,phone,towerWing,flatNumber,isMember\n\"Asha, Rao\",9876543210,A,101,yes\n");
        Assert.Null(quoted.Error);
        Assert.Equal("Asha, Rao", quoted.Rows[0].FullName);
        Assert.True(quoted.Rows[0].IsMember);
        var escaped = ResidentCsvParser.SplitCsvLine("\"Asha \"\"Rao\"\"\",9876543210");
        Assert.Equal("Asha \"Rao\"", escaped[0]);
    }

    private static string InvokeDescribe(MethodInfo method, DbUpdateException exception) =>
        (string)method.Invoke(null, [exception])!;

    private static ReplaceSocietyDeliverySlotWindowsCommand WindowCommand(Guid societyId, IEnumerable<SocietyDeliverySlotWindowInput> windows) =>
        new(societyId, "PlatformAdmin", [], new ReplaceSocietyDeliverySlotWindowsRequest { Windows = windows.ToList() });

    private static SocietyDeliverySlotWindowInput Window(string start, string end, string label, bool active, bool isDefault, int capacity = 5) =>
        new()
        {
            StartTime = start,
            EndTime = end,
            Label = label,
            Capacity = capacity,
            IsDefault = isDefault,
            IsActive = active,
            SortOrder = 1,
        };

    private static AssignShelfCommandHandler CreateAssignShelf(
        InMemoryRepository<Package> packages,
        IFeatureFlags flags,
        InMemoryRepository<Shelf>? shelves = null) =>
        new(
            packages,
            new InMemoryRepository<PackageIntake>(),
            shelves ?? new InMemoryRepository<Shelf>(),
            new InMemoryRepository<Resident>(),
            new InMemoryRepository<OtpLog>(),
            new InMemoryRepository<DeliverySlot>(),
            new InMemoryRepository<SocietyDeliverySlotWindow>(),
            new InMemoryRepository<Notification>(),
            new InMemoryRepository<PackageImage>(),
            new InMemoryRepository<PackageCustodyHop>(),
            new InMemoryRepository<User>(),
            new InMemoryRepository<ShelfAssignIdempotency>(),
            new HubManagement.Application.Intake.Services.IntakeNotificationChannel(),
            flags,
            NullLogger<AssignShelfCommandHandler>.Instance,
            new SensitiveAuditWriter(new InMemoryRepository<AuditLog>(), new RecordingUnitOfWork()),
            new RecordingUnitOfWork());

    private static Package CreatePackage(Guid societyId, Guid residentId, PackageStatus status, DateTime? receivedAt = null) =>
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
            receivedAt ?? DateTime.UtcNow);
}
