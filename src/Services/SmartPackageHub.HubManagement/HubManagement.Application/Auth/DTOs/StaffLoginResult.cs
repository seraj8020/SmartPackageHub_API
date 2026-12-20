using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record StaffLoginResult(
        bool Succeeded,
        string? Token,
        Guid? UserId,
        string? Username,
        string? Role,
        IReadOnlyList<Guid> SocietyIds,
        Guid? PrimarySocietyId,
        string Message);
}
