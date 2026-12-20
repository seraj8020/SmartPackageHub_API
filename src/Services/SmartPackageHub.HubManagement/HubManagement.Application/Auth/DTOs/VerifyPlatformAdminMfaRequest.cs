using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class VerifyPlatformAdminMfaRequest
    {
        public string? MfaToken { get; set; }
        public string? Code { get; set; }
    }
}
