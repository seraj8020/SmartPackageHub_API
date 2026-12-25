using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed record EmailSendRequest(
        string ToAddress,
        string Subject,
        string PlainTextBody,
        string? IdempotencyKey = null);
}
