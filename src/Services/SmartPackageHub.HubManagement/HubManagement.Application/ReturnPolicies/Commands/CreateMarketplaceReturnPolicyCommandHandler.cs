using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Application.ReturnPolicies.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.ReturnPolicies.Commands
{
    public sealed class CreateMarketplaceReturnPolicyCommandHandler
        : IRequestHandler<CreateMarketplaceReturnPolicyCommand, MarketplaceReturnPolicyResult>
    {
        private readonly IRepository<MarketplaceReturnPolicy> _policies;
        private readonly IUnitOfWork _unitOfWork;

        public CreateMarketplaceReturnPolicyCommandHandler(
            IRepository<MarketplaceReturnPolicy> policies,
            IUnitOfWork unitOfWork)
        {
            _policies = policies;
            _unitOfWork = unitOfWork;
        }

        public async Task<MarketplaceReturnPolicyResult> Handle(
            CreateMarketplaceReturnPolicyCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!MarketplaceReturnPolicyMapper.IsPlatformAdmin(request.CallerRole))
                return MarketplaceReturnPolicyResult.Fail(403, "Platform admin access is required to manage return policies.");

            var input = request.Input;
            if (input is null || string.IsNullOrWhiteSpace(input.SellerName))
                return MarketplaceReturnPolicyResult.Fail(400, "Seller / marketplace name is required.");

            var existing = await _policies.ListAsync(noTracking: true, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (existing.Any(item => MarketplaceReturnPolicyMapper.IsSameKey(item, input.SellerName, input.Category)))
                return MarketplaceReturnPolicyResult.Fail(409, "A return policy for this seller and category already exists.");

            MarketplaceReturnPolicy entity;
            try
            {
                entity = MarketplaceReturnPolicy.Create(
                    input.SellerName,
                    input.Category,
                    input.ReturnWindowDays,
                    input.IsNonReturnable,
                    input.Notes,
                    input.IsActive);
            }
            catch (ArgumentException ex)
            {
                return MarketplaceReturnPolicyResult.Fail(400, ex.Message);
            }

            _policies.Insert(entity);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return MarketplaceReturnPolicyResult.Ok(MarketplaceReturnPolicyMapper.ToDto(entity), 201);
        }
    }
}
