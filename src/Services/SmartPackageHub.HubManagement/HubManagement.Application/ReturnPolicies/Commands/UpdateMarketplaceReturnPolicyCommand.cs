using HubManagement.Application.ReturnPolicies.DTOs;
using MediatR;

namespace HubManagement.Application.ReturnPolicies.Commands
{
    public sealed record UpdateMarketplaceReturnPolicyCommand(
        Guid Id,
        string CallerRole,
        MarketplaceReturnPolicyInput Input) : IRequest<MarketplaceReturnPolicyResult>;
}
