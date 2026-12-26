using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Application.ReturnPolicies.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.ReturnPolicies.Queries
{
    public sealed class ListMarketplaceReturnPoliciesQueryHandler
        : IRequestHandler<ListMarketplaceReturnPoliciesQuery, List<MarketplaceReturnPolicyDto>>
    {
        private readonly IRepository<MarketplaceReturnPolicy> _policies;

        public ListMarketplaceReturnPoliciesQueryHandler(IRepository<MarketplaceReturnPolicy> policies)
        {
            _policies = policies;
        }

        public async Task<List<MarketplaceReturnPolicyDto>> Handle(
            ListMarketplaceReturnPoliciesQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var all = await _policies.ListAsync(
                predicate: request.IncludeInactive ? null : policy => policy.IsActive,
                noTracking: true,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            IEnumerable<MarketplaceReturnPolicy> filtered = all;
            if (!string.IsNullOrWhiteSpace(request.Seller))
            {
                var term = request.Seller.Trim();
                filtered = filtered.Where(policy =>
                    policy.SellerName.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return filtered
                .OrderBy(policy => policy.SellerName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(policy => policy.Category is null ? 0 : 1)
                .ThenBy(policy => policy.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(MarketplaceReturnPolicyMapper.ToDto)
                .ToList();
        }
    }
}
