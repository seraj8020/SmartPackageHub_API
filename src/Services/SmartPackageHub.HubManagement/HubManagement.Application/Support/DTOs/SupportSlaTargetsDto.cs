using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SupportSlaTargetsDto
    {
        public string BusinessHours { get; set; } = "Monday–Friday, 09:00–18:00 society local time";
        public string P1FirstResponse { get; set; } = "4 business hours";
        public string P1Resolution { get; set; } = "1 business day";
        public string P2FirstResponse { get; set; } = "1 business day";
        public string P2Resolution { get; set; } = "3 business days";
        public string P3FirstResponse { get; set; } = "2 business days";
        public string P3Resolution { get; set; } = "5 business days";
        public int RightsSlaDays { get; set; } = 30;
        public int RightsAcknowledgeBusinessDays { get; set; } = 2;
        public string RightsAcknowledge { get; set; } = "2 business days";
        public string RightsFulfil { get; set; } = "30 calendar days";
        public string RightsSla { get; set; } = "US-SPH-10 rights SLA";
    }
}
