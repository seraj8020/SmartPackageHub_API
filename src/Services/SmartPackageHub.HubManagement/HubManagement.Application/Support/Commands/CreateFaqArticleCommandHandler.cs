using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Commands
{
    public sealed class CreateFaqArticleCommandHandler
        : IRequestHandler<CreateFaqArticleCommand, FaqCommandResult>
    {
        private readonly IRepository<FaqArticle> _faqs;
        private readonly IUnitOfWork _unitOfWork;

        public CreateFaqArticleCommandHandler(IRepository<FaqArticle> faqs, IUnitOfWork unitOfWork)
        {
            _faqs = faqs;
            _unitOfWork = unitOfWork;
        }

        public async Task<FaqCommandResult> Handle(
            CreateFaqArticleCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!IsAdmin(request.Role))
                return FaqCommandResult.Deny("Admin access required.");

            var payload = request.Request ?? throw new ArgumentNullException(nameof(request));
            try
            {
                var entity = FaqArticle.Create(
                    payload.Category,
                    payload.Question,
                    payload.Answer,
                    payload.SortOrder,
                    payload.IsPublished);
                _faqs.Insert(entity);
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
