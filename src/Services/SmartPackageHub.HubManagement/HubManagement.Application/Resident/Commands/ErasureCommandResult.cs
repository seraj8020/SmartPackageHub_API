using HubManagement.Application.HubResidents.DTOs;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record ErasureCommandResult(
        bool Succeeded,
        string Message,
        DataSubjectErasureRequestDto? Request = null,
        bool Forbidden = false,
        bool NotFound = false);
}
