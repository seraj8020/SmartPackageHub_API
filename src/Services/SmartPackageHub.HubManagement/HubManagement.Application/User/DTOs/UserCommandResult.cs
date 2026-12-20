using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubUsers.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record UserCommandResult(
        bool Found,
        bool Conflict,
        bool Succeeded,
        bool Forbidden,
        string Message,
        UserDetailsDto? User,
        string? ConflictField = null);
}
