using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class CreateDataRightsRequestDto
    {
        /// <summary>Access | Correction | Erasure</summary>
        public string RequestType { get; set; } = string.Empty;

        public string? Detail { get; set; }

        /// <summary>Required for Erasure.</summary>
        public bool Confirmed { get; set; }

        /// <summary>Correction: proposed FullName.</summary>
        public string? FullName { get; set; }

        /// <summary>Correction: proposed PhoneNumber.</summary>
        public string? PhoneNumber { get; set; }

        /// <summary>Correction: proposed TowerWing.</summary>
        public string? TowerWing { get; set; }

        /// <summary>Correction: proposed Flat / unit.</summary>
        public string? FlatNumber { get; set; }
    }
}
