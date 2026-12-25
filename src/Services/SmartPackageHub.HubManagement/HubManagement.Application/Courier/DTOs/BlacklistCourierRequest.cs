using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Couriers.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class BlacklistCourierRequest
    {
        public string? Reason { get; set; }
    }
}
