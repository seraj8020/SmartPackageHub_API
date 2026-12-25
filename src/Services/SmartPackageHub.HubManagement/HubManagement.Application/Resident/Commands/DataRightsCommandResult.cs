using HubManagement.Application.HubResidents.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.Commands
{
    [ExcludeFromCodeCoverage]
    public sealed record DataRightsCommandResult(
        bool Succeeded,
        string Message,
        DataSubjectRightsRequestDto? Request = null,
        bool NotFound = false,
        bool Forbidden = false);
}
