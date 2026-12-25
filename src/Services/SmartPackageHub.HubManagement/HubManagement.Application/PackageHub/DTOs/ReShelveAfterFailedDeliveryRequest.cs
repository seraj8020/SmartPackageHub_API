using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.PackageHub.DTOs
{
    /// <summary>
    /// Optional intake slot when returning a package after resident-unavailable door attempt.
    /// When omitted, the previous slot is kept if still free; otherwise a free intake slot is suggested.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ReShelveAfterFailedDeliveryRequest
    {
        public string? ShelfCode { get; set; }
    }
}
