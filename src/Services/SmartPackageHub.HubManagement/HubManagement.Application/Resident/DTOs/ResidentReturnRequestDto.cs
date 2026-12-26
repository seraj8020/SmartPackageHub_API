using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    /// <summary>
    /// "Your return request" section — independent of hub intake damage.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ResidentReturnRequestDto
    {
        public Guid Id { get; set; }
        public Guid PackageId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime RequestedAtUtc { get; set; }
        public DateTime? PickupWindowStartUtc { get; set; }
        public DateTime? PickupWindowEndUtc { get; set; }
        public string? PickupWindowLabel { get; set; }
        public IReadOnlyList<ResidentReturnPhotoDto> Photos { get; set; } = Array.Empty<ResidentReturnPhotoDto>();
    }
}
