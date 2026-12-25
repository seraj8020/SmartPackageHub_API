using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PlatformAdminPasswordChangeResult(
        bool Succeeded,
        bool Unauthorized,
        string Message);
}
