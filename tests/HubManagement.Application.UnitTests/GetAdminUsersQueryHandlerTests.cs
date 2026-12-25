using AutoMapper;
using HubManagement.Application.HubUsers.Queries;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Moq;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class GetAdminUsersQueryHandlerTests
{
    [Fact]
    public async Task StaffList_ExcludesResidentsAndMapsSocietyNames()
    {
        var society = CreateSociety("Staff Society");
        var other = CreateSociety("Other Society");
        var staff = User.Create("desk.staff", ContactInfo.Create("desk@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500101");
        var outsider = User.Create("other.staff", ContactInfo.Create("other@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500102");
        var residentUser = User.Create("resident.user", ContactInfo.Create("resident@example.com"), Role.Create(RoleType.Resident), phoneNumber: "9876500103");
        var resident = Resident.Create(society.Id, residentUser.Id, "Asha Rao", "9876500103", "A", "101", true, (Uri?)null, true);

        var handler = CreateHandler(
            [staff, outsider, residentUser],
            [UserSociety.Create(staff.Id, society.Id), UserSociety.Create(outsider.Id, other.Id)],
            [society, other],
            [resident]);

        var result = await handler.Handle(new GetAdminUsersQuery("PlatformAdmin", []), CancellationToken.None);

        Assert.False(result.Forbidden);
        Assert.Equal(2, result.Users.Count);
        Assert.DoesNotContain(result.Users, row => row.Id == residentUser.Id);
        var staffRow = Assert.Single(result.Users, row => row.Id == staff.Id);
        Assert.Contains(society.Id, staffRow.SocietyIds);
        Assert.Contains(society.Name, staffRow.SocietyNames);
    }

    [Fact]
    public async Task ResidentList_ReturnsOnlyResidentRows()
    {
        var society = CreateSociety("Resident Society");
        var staff = User.Create("desk.staff", ContactInfo.Create("desk@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500201");
        var residentUser = User.Create("resident.user", ContactInfo.Create("resident@example.com"), Role.Create(RoleType.Resident), phoneNumber: "9876500202");
        var inactiveUser = User.Create("inactive.user", ContactInfo.Create("inactive@example.com"), Role.Create(RoleType.Resident), phoneNumber: "9876500203");
        var orphan = Resident.Create(society.Id, Guid.NewGuid(), "Missing User", "9876500204", "B", "202", false, (Uri?)null, true);
        var active = Resident.Create(society.Id, residentUser.Id, "Asha Rao", "9876500202", "A", "101", true, (Uri?)null, true);
        var inactive = Resident.Create(society.Id, inactiveUser.Id, "Old Resident", "9876500203", "C", "303", false, (Uri?)null, false);

        var handler = CreateHandler(
            [staff, residentUser, inactiveUser],
            [UserSociety.Create(staff.Id, society.Id)],
            [society],
            [active, inactive, orphan]);

        var result = await handler.Handle(new GetAdminUsersQuery("PlatformAdmin", [], ResidentsOnly: true), CancellationToken.None);

        Assert.Equal(2, result.Users.Count);
        var activeRow = Assert.Single(result.Users, row => row.Id == residentUser.Id);
        Assert.Equal("Asha Rao", activeRow.Username);
        Assert.Equal("Resident", activeRow.Role);
        Assert.Equal("Active", activeRow.Status);
        Assert.Equal("101", activeRow.UnitNumber);
        Assert.Contains(society.Name, activeRow.SocietyNames);
        var inactiveRow = Assert.Single(result.Users, row => row.Id == inactiveUser.Id);
        Assert.Equal("Not Active", inactiveRow.Status);
    }

    [Fact]
    public async Task SocietyAdmin_SeesOnlyOwnSocietyStaffAndResidents()
    {
        var society = CreateSociety("Home Society");
        var other = CreateSociety("Away Society");
        var homeStaff = User.Create("home.staff", ContactInfo.Create("home@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500301");
        var awayStaff = User.Create("away.staff", ContactInfo.Create("away@example.com"), Role.Create(RoleType.Staff), phoneNumber: "9876500302");
        var homeResidentUser = User.Create("home.resident", ContactInfo.Create("homer@example.com"), Role.Create(RoleType.Resident), phoneNumber: "9876500303");
        var awayResidentUser = User.Create("away.resident", ContactInfo.Create("awayr@example.com"), Role.Create(RoleType.Resident), phoneNumber: "9876500304");

        var handler = CreateHandler(
            [homeStaff, awayStaff, homeResidentUser, awayResidentUser],
            [UserSociety.Create(homeStaff.Id, society.Id), UserSociety.Create(awayStaff.Id, other.Id)],
            [society, other],
            [
                Resident.Create(society.Id, homeResidentUser.Id, "Home Resident", "9876500303", "A", "101", true, (Uri?)null, true),
                Resident.Create(other.Id, awayResidentUser.Id, "Away Resident", "9876500304", "B", "202", true, (Uri?)null, true)
            ]);

        var staff = await handler.Handle(new GetAdminUsersQuery("Admin", [society.Id]), CancellationToken.None);
        var residents = await handler.Handle(new GetAdminUsersQuery("Admin", [society.Id], ResidentsOnly: true), CancellationToken.None);

        Assert.Equal(homeStaff.Id, Assert.Single(staff.Users).Id);
        Assert.Equal(homeResidentUser.Id, Assert.Single(residents.Users).Id);
    }

    [Fact]
    public async Task NonAdminAndUnlinkedAdmin_AreForbidden()
    {
        var handler = CreateHandler([], [], [], []);

        var staffCaller = await handler.Handle(new GetAdminUsersQuery("Staff", []), CancellationToken.None);
        var unlinked = await handler.Handle(new GetAdminUsersQuery("Admin", []), CancellationToken.None);

        Assert.True(staffCaller.Forbidden);
        Assert.Equal("Admin access required.", staffCaller.Message);
        Assert.True(unlinked.Forbidden);
        Assert.Equal("No society is linked to this admin.", unlinked.Message);
    }

    private static GetAdminUsersQueryHandler CreateHandler(
        IReadOnlyList<User> users,
        IReadOnlyList<UserSociety> links,
        IReadOnlyList<Society> societies,
        IReadOnlyList<Resident> residents)
    {
        var userRepo = new InMemoryRepository<User>();
        foreach (var user in users)
            userRepo.Seed(user);
        var linkRepo = new InMemoryRepository<UserSociety>();
        foreach (var link in links)
            linkRepo.Seed(link);
        var societyRepo = new InMemoryRepository<Society>();
        foreach (var society in societies)
            societyRepo.Seed(society);
        var residentRepo = new InMemoryRepository<Resident>();
        foreach (var resident in residents)
            residentRepo.Seed(resident);

        return new GetAdminUsersQueryHandler(Mock.Of<IMapper>(), userRepo, linkRepo, societyRepo, residentRepo);
    }

    private static Society CreateSociety(string name) =>
        Society.Create(
            name,
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "ops@example.com",
            "9800000001");
}
