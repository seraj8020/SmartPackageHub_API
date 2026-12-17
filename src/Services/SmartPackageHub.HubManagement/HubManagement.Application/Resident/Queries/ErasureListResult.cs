using HubManagement.Application.HubResidents.DTOs;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record ErasureListResult(
        bool Succeeded,
        string Message,
        IReadOnlyList<DataSubjectErasureRequestDto> Items,
        bool Forbidden = false);
}
