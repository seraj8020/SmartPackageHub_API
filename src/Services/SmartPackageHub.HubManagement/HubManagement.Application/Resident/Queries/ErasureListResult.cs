using HubManagement.Application.HubResidents.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.Queries
{
    [ExcludeFromCodeCoverage]
    public sealed record ErasureListResult(
        bool Succeeded,
        string Message,
        IReadOnlyList<DataSubjectErasureRequestDto> Items,
        bool Forbidden = false);
}
