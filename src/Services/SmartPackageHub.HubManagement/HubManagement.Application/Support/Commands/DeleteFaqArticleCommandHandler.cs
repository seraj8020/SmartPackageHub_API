using HubManagement.Application.Support.DTOs;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Commands
{
    public sealed class DeleteFaqArticleCommandHandler
        : IRequestHandler<DeleteFaqArticleCommand, FaqCommandResult>
    {
        private readonly IRepository<FaqArticle> _faqs;
        private readonly IUnitOfWork _unitOfWork;

        public DeleteFaqArticleCommandHandler(IRepository<FaqArticle> faqs, IUnitOfWork unitOfWork)
        {
            _faqs = faqs;
            _unitOfWork = unitOfWork;
        }

        public async Task<FaqCommandResult> Handle(
            DeleteFaqArticleCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!IsAdmin(request.Role))
                return FaqCommandResult.Deny("Admin access required.");

            var entity = await _faqs.GetByIdAsync(request.Id).ConfigureAwait(false);
            if (entity is null)
                return FaqCommandResult.NotFound("FAQ entry was not found.");

            _faqs.Delete(entity);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return FaqCommandResult.OkList(Array.Empty<FaqArticleDto>());
        }

        private static bool IsAdmin(string role) =>
            string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
    }
}
