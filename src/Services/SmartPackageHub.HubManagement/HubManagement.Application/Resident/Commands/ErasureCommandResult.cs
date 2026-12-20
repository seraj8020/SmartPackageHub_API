using HubManagement.Application.HubResidents.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.Commands
{
    [ExcludeFromCodeCoverage]
    public sealed record ErasureCommandResult(
        bool Succeeded,
        string Message,
        DataSubjectErasureRequestDto? Request = null,
        bool Forbidden = false,
        bool NotFound = false);
}
