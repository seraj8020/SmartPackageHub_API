using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed record SmsSendResult(
        bool Succeeded,
        string? ProviderRequestId,
        string? ErrorMessage,
        bool IsDuplicateIgnored = false);
}
