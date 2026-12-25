using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class FaqCommandResult
    {
        public bool Found { get; init; } = true;
        public bool Succeeded { get; init; }
        public bool Forbidden { get; init; }
        public string Message { get; init; } = string.Empty;
        public FaqArticleDto? Article { get; init; }
        public IReadOnlyList<FaqArticleDto> Articles { get; init; } = Array.Empty<FaqArticleDto>();

        public static FaqCommandResult Ok(FaqArticleDto article) =>
            new() { Succeeded = true, Article = article, Articles = [article] };

        public static FaqCommandResult OkList(IReadOnlyList<FaqArticleDto> articles) =>
            new() { Succeeded = true, Articles = articles };

        public static FaqCommandResult Fail(string message, bool found = true) =>
            new() { Found = found, Succeeded = false, Message = message };

        public static FaqCommandResult NotFound(string message) =>
            Fail(message, found: false);

        public static FaqCommandResult Deny(string message) =>
            new() { Found = true, Succeeded = false, Forbidden = true, Message = message };
    }
}
