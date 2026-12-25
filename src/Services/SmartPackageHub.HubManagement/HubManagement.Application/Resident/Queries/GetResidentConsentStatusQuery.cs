using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record GetResidentConsentStatusQuery(Guid ResidentId)
        : IRequest<ResidentConsentStatusDto?>;
}
