using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class DamageIntakeRequest
    {
        public string? ImageBase64 { get; set; }
        public string? Note { get; set; }
    }
}
