using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record AddResidentResult(
        bool Succeeded,
        bool Conflict,
        Guid? Id,
        string Message);
}
