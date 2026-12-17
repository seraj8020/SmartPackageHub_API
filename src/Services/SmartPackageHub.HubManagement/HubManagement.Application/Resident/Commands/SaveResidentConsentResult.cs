using HubManagement.Application.HubResidents.DTOs;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record SaveResidentConsentResult(
        bool Succeeded,
        string Message,
        ResidentConsentStatusDto? Status);
}
