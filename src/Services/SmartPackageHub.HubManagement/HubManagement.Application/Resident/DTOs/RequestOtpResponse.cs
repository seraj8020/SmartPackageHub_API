using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record RequestOtpResponse(
        bool ResidentFound,
        Guid? ResidentId,
        string? Otp,
        string Message,
        bool SmsQueued = false);
}
