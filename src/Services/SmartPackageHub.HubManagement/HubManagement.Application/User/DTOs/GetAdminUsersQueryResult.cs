using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubUsers.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record GetAdminUsersQueryResult(bool Forbidden, bool Succeeded, string Message, IReadOnlyList<UserDetailsDto> Users);
}