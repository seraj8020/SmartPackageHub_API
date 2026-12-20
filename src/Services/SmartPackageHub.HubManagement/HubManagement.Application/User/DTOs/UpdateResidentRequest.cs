using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubUsers.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class UpdateResidentRequest
    {
        public string Username { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string TowerWing { get; set; } = string.Empty;
        public string UnitNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public Guid? SocietyId { get; set; }
    }
}
