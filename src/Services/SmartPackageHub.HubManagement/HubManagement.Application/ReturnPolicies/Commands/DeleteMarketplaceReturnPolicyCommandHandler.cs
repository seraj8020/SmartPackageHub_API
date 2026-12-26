using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Application.ReturnPolicies.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.ReturnPolicies.Commands
{
    public sealed class DeleteMarketplaceReturnPolicyCommandHandler
        : IRequestHandler<DeleteMarketplaceReturnPolicyCommand, MarketplaceReturnPolicyResult>
    {
        private readonly IRepository<MarketplaceReturnPolicy> _policies;
        private readonly IUnitOfWork _unitOfWork;

        public DeleteMarketplaceReturnPolicyCommandHandler(
            IRepository<MarketplaceReturnPolicy> policies,
            IUnitOfWork unitOfWork)
        {
            _policies = policies;
            _unitOfWork = unitOfWork;
        }

        public async Task<MarketplaceReturnPolicyResult> Handle(
            DeleteMarketplaceReturnPolicyCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!MarketplaceReturnPolicyMapper.IsPlatformAdmin(request.CallerRole))
                return MarketplaceReturnPolicyResult.Fail(403, "Platform admin access is required to manage return policies.");

            var entity = await _policies.GetByIdAsync(request.Id).ConfigureAwait(false);
            if (entity is null)
                return MarketplaceReturnPolicyResult.Fail(404, "Return policy not found.");

            _policies.Delete(entity);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return MarketplaceReturnPolicyResult.OkMessage("Return policy removed.");
        }
    }
}
