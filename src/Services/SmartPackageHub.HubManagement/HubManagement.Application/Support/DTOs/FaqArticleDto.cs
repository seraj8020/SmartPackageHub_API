using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class FaqArticleDto
    {
        public Guid Id { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public bool IsPublished { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }
}
