using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Scans.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ScanHandoverRequest
    {
        public string? Code { get; set; }
        public string? Notes { get; set; }
    }
}
