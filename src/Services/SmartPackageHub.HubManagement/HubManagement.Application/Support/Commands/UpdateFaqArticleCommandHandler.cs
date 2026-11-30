using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Commands
{
    public sealed class UpdateFaqArticleCommandHandler
        : IRequestHandler<UpdateFaqArticleCommand, FaqCommandResult>
    {
        private readonly IRepository<FaqArticle> _faqs;
        private readonly IUnitOfWork _unitOfWork;

        public UpdateFaqArticleCommandHandler(IRepository<FaqArticle> faqs, IUnitOfWork unitOfWork)
        {
            _faqs = faqs;
            _unitOfWork = unitOfWork;
        }

        public async Task<FaqCommandResult> Handle(
            UpdateFaqArticleCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!IsAdmin(request.Role))
                return FaqCommandResult.Deny("Admin access required.");

            var payload = request.Request ?? throw new ArgumentNullException(nameof(request));
            var entity = await _faqs.GetByIdAsync(request.Id).ConfigureAwait(false);
            if (entity is null)
                return FaqCommandResult.NotFound("FAQ entry was not found.");

            try
            {
                entity.Update(
                    payload.Category,
                    payload.Question,
                    payload.Answer,
                    payload.SortOrder,
                    payload.IsPublished);
                _faqs.Update(entity);
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return FaqCommandResult.Ok(FaqArticleMapper.Map(entity));
            }
            catch (ArgumentException ex)
            {
                return FaqCommandResult.Fail(ex.Message);
            }
        }

        private static bool IsAdmin(string role) =>
            string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
    }
}
