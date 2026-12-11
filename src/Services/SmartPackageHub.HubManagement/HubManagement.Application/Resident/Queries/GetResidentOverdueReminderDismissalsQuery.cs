using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record GetResidentOverdueReminderDismissalsQuery(Guid ResidentId)
        : IRequest<IReadOnlyList<ResidentOverdueReminderDismissalDto>>;
}
