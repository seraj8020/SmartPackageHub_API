using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.ReturnPolicies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class MarketplaceReturnPolicyDto
    {
        public Guid Id { get; set; }
        public string SellerName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public int ReturnWindowDays { get; set; }
        public bool IsNonReturnable { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }
}
