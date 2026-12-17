using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record GetMyErasureRequestQuery(Guid ResidentId)
        : IRequest<DataSubjectErasureRequestDto?>;
}
