using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PlatformAdminForgotUsernameResult(
        bool Succeeded,
        string? Username,
        string? EmailHint,
        string Message);
}
