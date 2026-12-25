using HubManagement.Core.Hubs.Entities;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyOffboardStatusDto
    {
        public Guid SocietyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phase { get; set; } = "Live";
        public bool IsAccessBlocked { get; set; }
        public int CoolOffDays { get; set; } = 60;
        public Guid? ExportPackId { get; set; }
        public DateTime? ExportGeneratedAtUtc { get; set; }
        public DateTime? CoolOffStartedAtUtc { get; set; }
        public DateTime? CoolOffEndsAtUtc { get; set; }
        public DateTime? WipedAtUtc { get; set; }
        public bool CanStartCoolOff { get; set; }
        public bool CanWipe { get; set; }

        public static SocietyOffboardStatusDto From(Society society)
        {
            ArgumentNullException.ThrowIfNull(society);
            var now = DateTime.UtcNow;
            return new SocietyOffboardStatusDto
            {
                SocietyId = society.Id,
                Name = society.Name,
                Phase = society.OffboardPhase,
                IsAccessBlocked = society.IsAccessBlocked,
                CoolOffDays = society.OffboardCoolOffDays,
                ExportPackId = society.ExportPackId,
                ExportGeneratedAtUtc = society.ExportGeneratedAtUtc,
                CoolOffStartedAtUtc = society.CoolOffStartedAtUtc,
                CoolOffEndsAtUtc = society.CoolOffEndsAtUtc,
                WipedAtUtc = society.WipedAtUtc,
                CanStartCoolOff = society.IsLive && society.ExportGeneratedAtUtc.HasValue,
                CanWipe = society.CoolOffEndsAtUtc.HasValue
                    && !society.WipedAtUtc.HasValue
                    && now >= society.CoolOffEndsAtUtc.Value,
            };
        }
    }
}
