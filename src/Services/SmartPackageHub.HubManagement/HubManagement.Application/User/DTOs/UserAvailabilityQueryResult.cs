using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubUsers.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record UserAvailabilityQueryResult(bool Forbidden, bool Succeeded, string Message, bool Available);
}