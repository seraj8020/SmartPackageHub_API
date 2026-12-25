using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ResetPlatformAdminPasswordRequest
    {
        public string? ResetToken { get; set; }
        public string? Code { get; set; }
        public string? NewPassword { get; set; }
    }
}
