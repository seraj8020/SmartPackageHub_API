using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.ReturnPolicies.Services
{
    internal static class MarketplaceReturnPolicyMapper
    {
        public static MarketplaceReturnPolicyDto ToDto(MarketplaceReturnPolicy entity) => new()
        {
            Id = entity.Id,
            SellerName = entity.SellerName,
            Category = entity.Category,
            ReturnWindowDays = entity.ReturnWindowDays,
            IsNonReturnable = entity.IsNonReturnable,
            Notes = entity.Notes,
            IsActive = entity.IsActive,
            CreatedAtUtc = entity.CreatedAtUtc,
            UpdatedAtUtc = entity.UpdatedAtUtc,
        };

        public static bool IsSameKey(MarketplaceReturnPolicy existing, string sellerName, string? category)
        {
            var normalizedCategory = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
            return string.Equals(existing.SellerName, sellerName.Trim(), StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(existing.Category, normalizedCategory, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPlatformAdmin(string? role) =>
            string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase);
    }
}
