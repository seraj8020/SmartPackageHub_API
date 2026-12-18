using HubManagement.Application.HubResidents.DTOs;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record DataRightsCommandResult(
        bool Succeeded,
        string Message,
        DataSubjectRightsRequestDto? Request = null,
        bool NotFound = false,
        bool Forbidden = false);
}
