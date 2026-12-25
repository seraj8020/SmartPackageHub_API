using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class PlatformAdminSessionProbeDto
    {
        public Guid UserId { get; set; }
        public string Role { get; set; } = string.Empty;
        public IReadOnlyList<Guid> SocietyIds { get; set; } = [];
    }
}
