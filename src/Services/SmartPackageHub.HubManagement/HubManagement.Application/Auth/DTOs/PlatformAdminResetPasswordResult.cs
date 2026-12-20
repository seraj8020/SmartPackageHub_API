using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PlatformAdminResetPasswordResult(
        bool Succeeded,
        string Message);
}
