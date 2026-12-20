using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class PlatformAdminLoginRequest
    {
        public string? Username { get; set; }
        public string? Password { get; set; }
    }
}
