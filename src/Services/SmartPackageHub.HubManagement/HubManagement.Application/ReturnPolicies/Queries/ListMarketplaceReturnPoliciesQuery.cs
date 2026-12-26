using HubManagement.Application.ReturnPolicies.DTOs;
using MediatR;

namespace HubManagement.Application.ReturnPolicies.Queries
{
    public sealed record ListMarketplaceReturnPoliciesQuery(
        string? Seller = null,
        bool IncludeInactive = false) : IRequest<List<MarketplaceReturnPolicyDto>>;
}
