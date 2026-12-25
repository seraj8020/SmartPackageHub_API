using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ForgotPlatformAdminUsernameRequest
    {
        public string? Email { get; set; }
    }
}
