using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ParseLabelRequest
    {
        public string? Text { get; set; }
    }
}
