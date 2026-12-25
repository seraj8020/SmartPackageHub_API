using HubManagement.Core.Hubs.ValueObjects;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public class ResidentDto
    {
        public string? FullName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? TowerWing { get; set; }
        public UnitNumber? Unit { get; set; } //flat number
    }
}
