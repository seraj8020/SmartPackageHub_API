using HubManagement.Application.Courier.Services;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Returns.Services;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.UnitTests;

public sealed class ApplicationMapperCoverageTests
{
    [Fact]
    public void MappersAndTimelines_ProjectOperationalRecords()
    {
        var society = Society.Create(
            "Mapper Society",
            Address.Create(new AddressData("1 Test Street", "Bengaluru", "KA", "560001", "IN")),
            "society@example.com",
            "9800000001");
        var resident = Resident.Create(society.Id, Guid.NewGuid(), "Priya Sharma", "9876543210", "A", "101", true, (Uri?)null, true);
        var rights = DataSubjectRightsRequest.Create(resident.Id, society.Id, "Access", 30, "Please send my profile");
        DataRightsTimeline.ApplyNewRequest(rights, "Asia/Kolkata", new DataRightsOptions());
        var mapped = DataRightsRequestMapper.ToDto(rights, new DataRightsMapContext { Resident = resident, IncludeAccessExport = true });

        var ticket = SupportRequest.Create(society.Id, resident.Id, "Pickup delay", "Delivery", "Normal", "The parcel is still waiting.", "hello@example.com", resident.FullName, resident.PhoneNumber, "A", "101");
        var ticketDto = SupportRequestMapper.ToDto(ticket, "Asia/Kolkata", 30, null);
        var rightsTicket = SupportRequest.Create(society.Id, resident.Id, "Need a copy of personal data", "Privacy", "High", "Please send my stored profile.", "hello@example.com");
        var rightsDto = SupportRequestMapper.ToDto(rightsTicket, "Asia/Kolkata", 30, rights);

        var packageReturn = PackageReturn.Create(Guid.NewGuid(), society.Id, resident.Id, PackageReturnReason.DamagedInside, "Broken seal");
        packageReturn.AddPhoto("returns/1.jpg", "abc", "image/jpeg", 20, 0);
        var returnDto = PackageReturnMapper.ToDto(packageReturn, packageReturn.Images, resident: resident, shelfCode: "R-01-1");

        var agent = CourierAgent.Create(society.Id, "Delhivery", "Ravi", "9876543210", "KA01AB1234", "B1");
        var blacklist = CourierBlacklist.Create(society.Id, "Delhivery", "Ravi", "9876543210", "Unsafe");
        var agentDto = CourierDtoMapper.ToAgentDto(agent, society.Name, blacklist);
        var blacklistDto = CourierDtoMapper.ToBlacklistDto(blacklist, society.Name);

        var start = DateTime.UtcNow.Date.AddHours(9);
        var slot = DeliverySlot.Create(society.Id, resident.Id, Guid.NewGuid(), start, start.AddHours(3));
        slot.Cancel();
        var history = DeliveryScheduleHistoryMapper.Map([slot], DeliverySlotWindows.FallbackDayWindows);
        var exportJson = ResidentAccessExportBuilder.Build(resident, society, rights);

        Assert.Equal("Access", mapped.RequestType);
        Assert.Equal("P2", ticketDto.Priority);
        Assert.Equal(SupportSlaPolicy.KindRights, rightsDto.SlaKind);
        Assert.Equal("R-01-1", returnDto.ShelfCode);
        Assert.True(agentDto.IsBlacklisted);
        Assert.True(blacklistDto.IsActive);
        Assert.True(CourierDtoMapper.PhonesMatch("9876543210", "+91-9876543210"));
        Assert.False(CourierDtoMapper.PhonesMatch(null, "9876543210"));
        Assert.Single(history);
        Assert.Contains("Priya", exportJson, StringComparison.Ordinal);
        Assert.Equal(2, DataRightsTimeline.AcknowledgeBusinessDays(new DataRightsOptions()));
        Assert.Equal(30, DataRightsTimeline.FulfilDays(new DataRightsOptions { SlaDays = 0 }));
        Assert.True(DeliverySlotWindows.IsSystemDefault("default"));
        Assert.False(DeliverySlotWindows.IsActiveStatus("cancelled"));
        Assert.Equal("9-12", DeliverySlotWindows.LabelFor(start, start.AddHours(3)));
        Assert.Equal("Morning", DeliverySlotWindows.RequireDefault(
        [
            new DeliverySlotWindowDefinition(TimeSpan.FromHours(9), TimeSpan.FromHours(12), "Morning", 5, true),
        ]).Label);
    }
}
