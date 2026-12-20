using HubManagement.Application.HubResidents.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.Queries
{
    [ExcludeFromCodeCoverage]
    public sealed record DataRightsListResult(
        bool Succeeded,
        string Message,
        IReadOnlyList<DataSubjectRightsRequestDto> Items,
        bool Forbidden = false);
}
