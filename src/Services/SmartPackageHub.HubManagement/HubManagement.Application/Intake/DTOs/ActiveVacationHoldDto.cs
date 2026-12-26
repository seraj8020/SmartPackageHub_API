using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ActiveVacationHoldDto
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int RemainingDays { get; set; }
    }
}
