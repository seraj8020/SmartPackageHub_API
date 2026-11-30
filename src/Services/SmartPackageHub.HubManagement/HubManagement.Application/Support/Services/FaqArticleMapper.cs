using HubManagement.Application.Support.DTOs;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.Support.Services
{
    public static class FaqArticleMapper
    {
        public static FaqArticleDto Map(FaqArticle article)
        {
            ArgumentNullException.ThrowIfNull(article);
            return new FaqArticleDto
            {
                Id = article.Id,
                Category = article.Category,
                Question = article.Question,
                Answer = article.Answer,
                SortOrder = article.SortOrder,
                IsPublished = article.IsPublished,
                CreatedAtUtc = article.CreatedAtUtc,
                UpdatedAtUtc = article.UpdatedAtUtc,
            };
        }

        public static IReadOnlyList<FaqArticleDto> MapOrdered(IEnumerable<FaqArticle> articles) =>
            articles
                .OrderBy(article => article.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(article => article.SortOrder)
                .ThenBy(article => article.Question, StringComparer.OrdinalIgnoreCase)
                .Select(Map)
                .ToList();

        public static bool MatchesSearch(FaqArticle article, string? query)
        {
            ArgumentNullException.ThrowIfNull(article);
            if (string.IsNullOrWhiteSpace(query))
                return true;

            var needle = query.Trim();
            return article.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)
                   || article.Question.Contains(needle, StringComparison.OrdinalIgnoreCase)
                   || article.Answer.Contains(needle, StringComparison.OrdinalIgnoreCase);
        }
    }
}
