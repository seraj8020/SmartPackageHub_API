using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Queries
{
    public sealed class GetPublishedFaqsQueryHandler
        : IRequestHandler<GetPublishedFaqsQuery, IReadOnlyList<FaqArticleDto>>
    {
        private readonly IRepository<FaqArticle> _faqs;

        public GetPublishedFaqsQueryHandler(IRepository<FaqArticle> faqs)
        {
            _faqs = faqs;
        }

        public Task<IReadOnlyList<FaqArticleDto>> Handle(
            GetPublishedFaqsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var category = request.Category?.Trim();
            var rows = _faqs
                .FetchMulti(article => article.IsPublished, noTracking: true)
                .AsEnumerable()
                .Where(article =>
                    string.IsNullOrWhiteSpace(category) ||
                    string.Equals(article.Category, category, StringComparison.OrdinalIgnoreCase))
                .Where(article => FaqArticleMapper.MatchesSearch(article, request.Query))
                .ToList();

            return Task.FromResult(FaqArticleMapper.MapOrdered(rows));
        }
    }
}
