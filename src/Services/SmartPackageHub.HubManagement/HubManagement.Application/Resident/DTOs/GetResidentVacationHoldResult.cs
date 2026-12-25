using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record GetResidentVacationHoldResult(bool ResidentFound, VacationHoldDto? Hold);
}
