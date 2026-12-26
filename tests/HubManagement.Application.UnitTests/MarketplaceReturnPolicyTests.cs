using AutoMapper;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.Intake.Commands;
using HubManagement.Application.Intake.DTOs;
using HubManagement.Application.Intake.Queries;
using HubManagement.Application.Intake.Services;
using HubManagement.Application.ReturnPolicies.Commands;
using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Application.ReturnPolicies.Queries;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;
using SmartPackageHub.Common.Services.Storage.Abstractions;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class MarketplaceReturnPolicyTests
{
    [Fact]
    public void Guard_BlocksWhenRemainingHoldDaysMeetOrExceedSellerAndCategoryWindow()
    {
        var arrival = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        var hold = CreateHold(arrival, arrival.AddDays(7));
        var policies = new List<MarketplaceReturnPolicy>
        {
            MarketplaceReturnPolicy.Create("Flipkart", null, 7),
            MarketplaceReturnPolicy.Create("Flipkart", "Apparel & Accessories", 10),
            MarketplaceReturnPolicy.Create("Flipkart", "Medicines", 2),
        };

        var exactDefault = VacationHoldReturnWindowGuard.Evaluate(hold, arrival, "Flipkart", "Miscellaneous", policies);
        Assert.True(exactDefault.Blocked);
        Assert.Equal(7, exactDefault.RemainingHoldDays);
        Assert.Equal(7, exactDefault.EffectiveReturnWindowDays);
        Assert.Contains("Flipkart", exactDefault.Reason, StringComparison.Ordinal);

        var apparelAllowed = VacationHoldReturnWindowGuard.Evaluate(hold, arrival, "Flipkart", "Apparel & Accessories", policies);
        Assert.False(apparelAllowed.Blocked);
        Assert.Equal(10, apparelAllowed.EffectiveReturnWindowDays);

        var medicinesBlocked = VacationHoldReturnWindowGuard.Evaluate(
            CreateHold(arrival, arrival.AddDays(2)),
            arrival,
            "Flipkart",
            "Medicines",
            policies);
        Assert.True(medicinesBlocked.Blocked);
        Assert.Equal(2, medicinesBlocked.EffectiveReturnWindowDays);
        Assert.Contains("Medicines", medicinesBlocked.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Guard_CountsRemainingDaysSoParcelArrivingOneDayBeforeReturnIsAccepted()
    {
        var start = DateTime.UtcNow.Date;
        var hold = CreateHold(start, start.AddDays(10));
        var oneDayBeforeEnd = start.AddDays(9);
        var policies = new List<MarketplaceReturnPolicy>
        {
            MarketplaceReturnPolicy.Create("Amazon.in", null, 7),
        };

        var nearReturn = VacationHoldReturnWindowGuard.Evaluate(hold, oneDayBeforeEnd, "Amazon", null, policies);
        Assert.False(nearReturn.Blocked);
        Assert.Equal(1, nearReturn.RemainingHoldDays);

        var earlyInHold = VacationHoldReturnWindowGuard.Evaluate(hold, start, "Amazon", null, policies);
        Assert.True(earlyInHold.Blocked);
        Assert.Equal(10, earlyInHold.RemainingHoldDays);
    }

    [Fact]
    public void Guard_AcceptsNonReturnableCategoryAndFallsBackToSevenDaysWhenUnconfigured()
    {
        var arrival = DateTime.UtcNow.Date;
        var longHold = CreateHold(arrival, arrival.AddDays(12));
        var shortHold = CreateHold(arrival, arrival.AddDays(6));
        var policies = new List<MarketplaceReturnPolicy>
        {
            MarketplaceReturnPolicy.Create("Meesho", "Beauty, Personal Care & Grocery", 0, isNonReturnable: true),
        };

        var nonReturnable = VacationHoldReturnWindowGuard.Evaluate(
            longHold,
            arrival,
            "Meesho",
            "Beauty, Personal Care & Grocery",
            policies);
        Assert.False(nonReturnable.Blocked);
        Assert.True(nonReturnable.IsNonReturnable);

        var unconfiguredBlocked = VacationHoldReturnWindowGuard.Evaluate(
            longHold,
            arrival,
            "UnknownStore",
            null,
            policies);
        Assert.True(unconfiguredBlocked.Blocked);
        Assert.Equal(7, unconfiguredBlocked.EffectiveReturnWindowDays);
        Assert.Contains("default 7-day", unconfiguredBlocked.Reason, StringComparison.Ordinal);

        var unconfiguredAllowed = VacationHoldReturnWindowGuard.Evaluate(
            shortHold,
            arrival,
            null,
            null,
            policies);
        Assert.False(unconfiguredAllowed.Blocked);
        Assert.Equal(7, unconfiguredAllowed.EffectiveReturnWindowDays);
    }

    [Fact]
    public async Task PolicyCrud_EnforcesPlatformAdminAndPreventsDuplicateKeys()
    {
        var repo = new InMemoryRepository<MarketplaceReturnPolicy>();
        var uow = new RecordingUnitOfWork();

        var create = new CreateMarketplaceReturnPolicyCommandHandler(repo, uow);
        var forbidden = await create.Handle(
            new CreateMarketplaceReturnPolicyCommand("Admin", new MarketplaceReturnPolicyInput { SellerName = "Flipkart", ReturnWindowDays = 7 }),
            CancellationToken.None);
        Assert.Equal(403, forbidden.StatusCode);

        var created = await create.Handle(
            new CreateMarketplaceReturnPolicyCommand(
                "PlatformAdmin",
                new MarketplaceReturnPolicyInput
                {
                    SellerName = "Flipkart",
                    Category = "Apparel & Accessories",
                    ReturnWindowDays = 10,
                    Notes = "Refund or exchange",
                }),
            CancellationToken.None);
        Assert.Equal(201, created.StatusCode);
        Assert.NotNull(created.Policy);
        Assert.Equal(10, created.Policy!.ReturnWindowDays);

        var duplicate = await create.Handle(
            new CreateMarketplaceReturnPolicyCommand(
                "PlatformAdmin",
                new MarketplaceReturnPolicyInput
                {
                    SellerName = "flipkart",
                    Category = "apparel & accessories",
                    ReturnWindowDays = 7,
                }),
            CancellationToken.None);
        Assert.Equal(409, duplicate.StatusCode);

        var update = new UpdateMarketplaceReturnPolicyCommandHandler(repo, uow);
        var updated = await update.Handle(
            new UpdateMarketplaceReturnPolicyCommand(
                created.Policy.Id,
                "PlatformAdmin",
                new MarketplaceReturnPolicyInput
                {
                    SellerName = "Flipkart",
                    Category = "Apparel & Accessories",
                    ReturnWindowDays = 14,
                    IsActive = false,
                }),
            CancellationToken.None);
        Assert.Equal(200, updated.StatusCode);
        Assert.Equal(14, updated.Policy!.ReturnWindowDays);

        var list = new ListMarketplaceReturnPoliciesQueryHandler(repo);
        Assert.Empty(await list.Handle(new ListMarketplaceReturnPoliciesQuery(), CancellationToken.None));
        Assert.Single(await list.Handle(new ListMarketplaceReturnPoliciesQuery("flip", IncludeInactive: true), CancellationToken.None));

        var delete = new DeleteMarketplaceReturnPolicyCommandHandler(repo, uow);
        var deleted = await delete.Handle(new DeleteMarketplaceReturnPolicyCommand(created.Policy.Id, "PlatformAdmin"), CancellationToken.None);
        Assert.Equal(200, deleted.StatusCode);
        Assert.Empty(await list.Handle(new ListMarketplaceReturnPoliciesQuery(IncludeInactive: true), CancellationToken.None));
    }

    [Fact]
    public async Task ConfirmIntake_RejectsLongVacationHoldAndAcceptsShortOrNonReturnable()
    {
        var society = Society.Create(
            "Policy Society",
            Address.Create(new AddressData("1 Road", "Bengaluru", "KA", "560001", "IN")),
            "ops@example.com",
            "9800000001");
        var staff = User.Create("staff.policy", ContactInfo.Create("staff@example.com"), Role.Create(RoleType.Staff), "Active");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Riya Nair", "9876543210", "A", "202", true, (string?)null, true);
        var today = DateTime.UtcNow.Date;
        var hold = VacationHold.Create(society.Id, resident.Id, today, today.AddDays(8), true);

        var packages = new InMemoryRepository<Package>();
        var intakes = new InMemoryRepository<PackageIntake>();
        var images = new InMemoryRepository<PackageImage>();
        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var societies = new InMemoryRepository<Society>();
        societies.Seed(society);
        var users = new InMemoryRepository<User>();
        users.Seed(staff);
        var userSocieties = new InMemoryRepository<UserSociety>();
        var shelves = new InMemoryRepository<Shelf>();
        var agents = new InMemoryRepository<CourierAgent>();
        var holds = new InMemoryRepository<VacationHold>();
        holds.Seed(hold);
        var policies = new InMemoryRepository<MarketplaceReturnPolicy>();
        policies.Seed(MarketplaceReturnPolicy.Create("Flipkart", "Smartphones & Electronics", 7));
        policies.Seed(MarketplaceReturnPolicy.Create("Flipkart", "Apparel & Accessories", 10));
        policies.Seed(MarketplaceReturnPolicy.Create("Amazon.in", "Beauty, Personal Care & Grocery", 0, isNonReturnable: true));
        var custody = new InMemoryRepository<PackageCustodyHop>();
        var audits = new InMemoryRepository<AuditLog>();
        var flags = new Mock<IFeatureFlags>();
        flags.SetupGet(f => f.CashOnDelivery).Returns(true);
        var uow = new RecordingUnitOfWork();

        var handler = new ConfirmIntakeCommandHandler(
            packages,
            intakes,
            images,
            residents,
            societies,
            users,
            userSocieties,
            shelves,
            agents,
            holds,
            policies,
            custody,
            Mock.Of<IParcelPhotoStore>(),
            new IntakeNotificationChannel(),
            flags.Object,
            NullLogger<ConfirmIntakeCommandHandler>.Instance,
            new SocietyAccessService(societies, residents),
            new SensitiveAuditWriter(audits, uow),
            uow);

        // 8 remaining hold days >= 7-day Flipkart Electronics window => 409 Conflict
        var blocked = await handler.Handle(
            new ConfirmIntakeCommand(new ConfirmIntakeRequest
            {
                Awb = "AWB12345678",
                Courier = "Delhivery",
                SellerName = "Flipkart",
                Category = "Smartphones & Electronics",
                ResidentId = resident.Id,
                SocietyId = society.Id,
                StaffUserId = staff.Id,
            }),
            CancellationToken.None);
        Assert.Equal(409, blocked.StatusCode);
        Assert.Empty(packages.Items);

        // 8 remaining hold days < 10-day Flipkart Apparel window => accepted & seller stored
        var accepted = await handler.Handle(
            new ConfirmIntakeCommand(new ConfirmIntakeRequest
            {
                Awb = "AWB87654321",
                Courier = "Delhivery",
                SellerName = "Flipkart",
                Category = "Apparel & Accessories",
                ResidentId = resident.Id,
                SocietyId = society.Id,
                StaffUserId = staff.Id,
            }),
            CancellationToken.None);
        Assert.Equal(200, accepted.StatusCode);
        Assert.Equal("Flipkart", accepted.Body!.SellerName);
        Assert.Single(packages.Items);
        Assert.Equal("Flipkart", packages.Items[0].SellerName);

        // Non-returnable category => accepted even during long hold
        var nonReturnableAccepted = await handler.Handle(
            new ConfirmIntakeCommand(new ConfirmIntakeRequest
            {
                Awb = "AWB11223344",
                Courier = "BlueDart",
                SellerName = "Amazon.in",
                Category = "Beauty, Personal Care & Grocery",
                ResidentId = resident.Id,
                SocietyId = society.Id,
                StaffUserId = staff.Id,
            }),
            CancellationToken.None);
        Assert.Equal(200, nonReturnableAccepted.StatusCode);
        Assert.Equal(2, packages.Items.Count);
    }

    [Fact]
    public async Task ResidentMatchAndSearch_AttachActiveVacationHold()
    {
        var societyId = Guid.NewGuid();
        var resident = Resident.Create(societyId, Guid.NewGuid(), "Kabir Sen", "9876543210", "B", "301", true, (string?)null, true);
        var today = DateTime.UtcNow.Date;
        var hold = VacationHold.Create(societyId, resident.Id, today, today.AddDays(5), true);

        var residents = new InMemoryRepository<Resident>();
        residents.Seed(resident);
        var holds = new InMemoryRepository<VacationHold>();
        holds.Seed(hold);

        var matchHandler = new MatchResidentsQueryHandler(Mock.Of<IMapper>(), residents, holds);
        var match = await matchHandler.Handle(new MatchResidentsQuery("B", "301", null, societyId), CancellationToken.None);
        Assert.Equal("matched", match.Status);
        Assert.NotNull(match.Matches[0].ActiveVacationHold);
        Assert.Equal(5, match.Matches[0].ActiveVacationHold!.RemainingDays);

        var searchHandler = new SearchResidentsQueryHandler(Mock.Of<IMapper>(), residents, holds);
        var hits = await searchHandler.Handle(new SearchResidentsQuery("Kabir", societyId), CancellationToken.None);
        Assert.Single(hits);
        Assert.NotNull(hits[0].ActiveVacationHold);
        Assert.Equal(5, hits[0].ActiveVacationHold!.RemainingDays);
    }

    private static VacationHold CreateHold(DateTime fromDate, DateTime toDate) =>
        VacationHold.Create(Guid.NewGuid(), Guid.NewGuid(), fromDate, toDate, true);
}
