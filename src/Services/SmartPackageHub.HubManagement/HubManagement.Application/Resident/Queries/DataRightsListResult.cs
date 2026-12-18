using HubManagement.Application.HubResidents.DTOs;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record DataRightsListResult(
        bool Succeeded,
        string Message,
        IReadOnlyList<DataSubjectRightsRequestDto> Items,
        bool Forbidden = false);
}
