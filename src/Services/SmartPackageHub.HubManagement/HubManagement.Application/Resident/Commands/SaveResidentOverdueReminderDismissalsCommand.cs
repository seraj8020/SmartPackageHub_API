using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record SaveResidentOverdueReminderDismissalsCommand(
        Guid ResidentId,
        IReadOnlyList<Guid> PackageIds) : IRequest<IReadOnlyList<ResidentOverdueReminderDismissalDto>>;
}
