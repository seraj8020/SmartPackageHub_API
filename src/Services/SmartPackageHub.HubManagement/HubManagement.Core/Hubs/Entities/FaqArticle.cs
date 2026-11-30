using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>Self-serve Support FAQ entry managed by admins.</summary>
    public sealed class FaqArticle : EntityBase, IAggregateRoot
    {
        public string Category { get; private set; } = string.Empty;
        public string Question { get; private set; } = string.Empty;
        public string Answer { get; private set; } = string.Empty;
        public int SortOrder { get; private set; }
        public bool IsPublished { get; private set; } = true;
        public DateTime CreatedAtUtc { get; private set; }
        public DateTime UpdatedAtUtc { get; private set; }

        private FaqArticle()
        {
        }

        private FaqArticle(
            string category,
            string question,
            string answer,
            int sortOrder,
            bool isPublished,
            DateTime nowUtc)
        {
            Category = category;
            Question = question;
            Answer = answer;
            SortOrder = sortOrder;
            IsPublished = isPublished;
            CreatedAtUtc = nowUtc;
            UpdatedAtUtc = nowUtc;
        }

        public static FaqArticle Create(
            string category,
            string question,
            string answer,
            int sortOrder,
            bool isPublished = true)
        {
            var cleanCategory = NormalizeCategory(category);
            var cleanQuestion = NormalizeQuestion(question);
            var cleanAnswer = NormalizeAnswer(answer);
            if (sortOrder < 0 || sortOrder > 10_000)
                throw new ArgumentOutOfRangeException(nameof(sortOrder), "Sort order must be 0–10000.");

            return new FaqArticle(
                cleanCategory,
                cleanQuestion,
                cleanAnswer,
                sortOrder,
                isPublished,
                DateTime.UtcNow);
        }

        public void Update(
            string category,
            string question,
            string answer,
            int sortOrder,
            bool isPublished)
        {
            Category = NormalizeCategory(category);
            Question = NormalizeQuestion(question);
            Answer = NormalizeAnswer(answer);
            if (sortOrder < 0 || sortOrder > 10_000)
                throw new ArgumentOutOfRangeException(nameof(sortOrder), "Sort order must be 0–10000.");
            SortOrder = sortOrder;
            IsPublished = isPublished;
            UpdatedAtUtc = DateTime.UtcNow;
        }

        private static string NormalizeCategory(string? category)
        {
            var value = (category ?? string.Empty).Trim();
            if (value.Length is < 2 or > 60)
                throw new ArgumentException("Category must be between 2 and 60 characters.", nameof(category));
            return value;
        }

        private static string NormalizeQuestion(string? question)
        {
            var value = (question ?? string.Empty).Trim();
            if (value.Length is < 5 or > 240)
                throw new ArgumentException("Question must be between 5 and 240 characters.", nameof(question));
            return value;
        }

        private static string NormalizeAnswer(string? answer)
        {
            var value = (answer ?? string.Empty).Trim();
            if (value.Length is < 5 or > 4000)
                throw new ArgumentException("Answer must be between 5 and 4000 characters.", nameof(answer));
            return value;
        }
    }
}
