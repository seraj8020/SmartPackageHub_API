using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Queries
{
    public sealed class GetAdminFaqsQueryHandler : IRequestHandler<GetAdminFaqsQuery, FaqCommandResult>
    {
        private readonly IRepository<FaqArticle> _faqs;

        public GetAdminFaqsQueryHandler(IRepository<FaqArticle> faqs)
        {
            _faqs = faqs;
        }

        public Task<FaqCommandResult> Handle(GetAdminFaqsQuery request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!IsAdmin(request.Role))
                return Task.FromResult(FaqCommandResult.Deny("Admin access required."));

            var category = request.Category?.Trim();
            var rows = _faqs
                .FetchMulti(noTracking: true)
                .AsEnumerable()
                .Where(article =>
                    string.IsNullOrWhiteSpace(category) ||
                    string.Equals(article.Category, category, StringComparison.OrdinalIgnoreCase))
                .Where(article => FaqArticleMapper.MatchesSearch(article, request.Query))
                .ToList();

            return Task.FromResult(FaqCommandResult.OkList(FaqArticleMapper.MapOrdered(rows)));
        }

        private static bool IsAdmin(string role) =>
            string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
    }
}
