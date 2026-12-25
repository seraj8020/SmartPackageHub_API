using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record GetResidentDueOverdueRemindersQuery(Guid ResidentId)
        : IRequest<ResidentDueOverdueRemindersDto>;
}
