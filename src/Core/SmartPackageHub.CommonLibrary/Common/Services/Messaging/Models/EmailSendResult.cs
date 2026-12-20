using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed record EmailSendResult(bool Succeeded, string? ProviderMessageId, string? ErrorMessage);
}
