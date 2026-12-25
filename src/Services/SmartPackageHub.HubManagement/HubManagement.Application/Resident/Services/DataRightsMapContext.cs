using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.HubResidents.Services
{
    public sealed class DataRightsMapContext
    {
        public Resident? Resident { get; init; }
        public string? TimeZoneId { get; init; }
        public int AcknowledgeBusinessDays { get; init; } = 2;
        public int FulfilDays { get; init; } = 30;
        public string? SocietyName { get; init; }
        public bool IncludeAccessExport { get; init; }
        public DateTime? NowUtc { get; init; }
    }
}
