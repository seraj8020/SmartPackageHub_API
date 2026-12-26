using HubManagement.Application.ReturnPolicies.DTOs;
using MediatR;

namespace HubManagement.Application.ReturnPolicies.Commands
{
    public sealed record CreateMarketplaceReturnPolicyCommand(
        string CallerRole,
        MarketplaceReturnPolicyInput Input) : IRequest<MarketplaceReturnPolicyResult>;
}
