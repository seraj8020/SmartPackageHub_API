using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record SaveResidentConsentCommand(
        Guid ResidentId,
        ResidentConsentAcceptanceDto Consent) : IRequest<SaveResidentConsentResult>;
}
