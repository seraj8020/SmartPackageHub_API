using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class FaqArticleInput
    {
        public string Category { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public bool IsPublished { get; set; } = true;
    }
}
