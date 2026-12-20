using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Messages.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record Fast2SmsWebhookResult(
        bool Received,
        bool Matched,
        Guid? NotificationId = null);
}
