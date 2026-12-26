using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.ReturnPolicies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class MarketplaceReturnPolicyInput
    {
        public string SellerName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public int ReturnWindowDays { get; set; } = 7;
        public bool IsNonReturnable { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
