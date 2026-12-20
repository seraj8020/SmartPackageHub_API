using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ResidentSupportConfigDto
    {
        public string SupportEmail { get; set; } = "hello@byonverse.com";
        public string? SupportPhone { get; set; }
    }
}
