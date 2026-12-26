using HubManagement.Application.ReturnPolicies.DTOs;
using MediatR;

namespace HubManagement.Application.ReturnPolicies.Commands
{
    public sealed record DeleteMarketplaceReturnPolicyCommand(
        Guid Id,
        string CallerRole) : IRequest<MarketplaceReturnPolicyResult>;
}
