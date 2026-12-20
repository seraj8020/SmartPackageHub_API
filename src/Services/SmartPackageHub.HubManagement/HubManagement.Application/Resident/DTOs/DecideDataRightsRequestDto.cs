using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class DecideDataRightsRequestDto
    {
        public string? Note { get; set; }

        /// <summary>When completing a Correction request, apply these values (optional overrides of payload).</summary>
        public string? FullName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? TowerWing { get; set; }
        public string? FlatNumber { get; set; }
    }
}
