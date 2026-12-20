using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PlatformAdminLoginResult(
        bool Succeeded,
        bool MfaRequired,
        string? MfaToken,
        string? EmailHint,
        string? DevelopmentCode,
        string? AccessToken,
        string Message,
        string? Role = null,
        string? Username = null,
        IReadOnlyList<Guid>? SocietyIds = null);
}
