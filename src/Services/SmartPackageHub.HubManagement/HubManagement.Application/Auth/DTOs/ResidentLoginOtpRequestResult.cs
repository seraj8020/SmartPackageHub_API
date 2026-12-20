using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ResidentLoginOtpRequestResult(
        bool Succeeded,
        bool NotFound,
        Guid? ResidentId,
        string? Otp,
        string Message);
}
