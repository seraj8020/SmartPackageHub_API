using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ForgotPlatformAdminPasswordRequest
    {
        public string? UsernameOrEmail { get; set; }
    }
}
