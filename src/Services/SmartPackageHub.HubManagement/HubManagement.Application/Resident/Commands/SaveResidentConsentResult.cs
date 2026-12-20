using HubManagement.Application.HubResidents.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.Commands
{
    [ExcludeFromCodeCoverage]
    public sealed record SaveResidentConsentResult(
        bool Succeeded,
        string Message,
        ResidentConsentStatusDto? Status);
}
