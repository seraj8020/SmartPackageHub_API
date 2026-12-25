using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PlatformAdminForgotPasswordResult(
        bool Succeeded,
        string? ResetToken,
        string? EmailHint,
        string? DevelopmentCode,
        string Message);
}
