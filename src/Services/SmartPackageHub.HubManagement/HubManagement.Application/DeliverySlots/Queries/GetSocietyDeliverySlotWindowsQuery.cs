using HubManagement.Application.DeliverySlots.DTOs;
using MediatR;

namespace HubManagement.Application.DeliverySlots.Queries
{
    public sealed record GetSocietyDeliverySlotWindowsQuery(
        Guid SocietyId,
        string Role,
        IReadOnlyCollection<Guid> SocietyIds)
        : IRequest<SocietyDeliverySlotWindowsCommandResult>;
}
