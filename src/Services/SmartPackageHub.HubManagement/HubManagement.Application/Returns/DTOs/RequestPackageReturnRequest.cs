using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Returns.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class RequestPackageReturnRequest
    {
        public Guid ResidentId { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime? PickupWindowStartUtc { get; set; }
        public DateTime? PickupWindowEndUtc { get; set; }
        public string? PickupWindowLabel { get; set; }
    }
}
