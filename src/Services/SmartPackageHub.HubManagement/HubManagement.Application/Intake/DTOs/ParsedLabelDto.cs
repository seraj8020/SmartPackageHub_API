using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ParsedLabelDto
    {
        public string? Courier { get; set; }
        public string? Awb { get; set; }
        public string? RecipientName { get; set; }
        public string? Tower { get; set; }
        public string? FlatNumber { get; set; }
    }
}
