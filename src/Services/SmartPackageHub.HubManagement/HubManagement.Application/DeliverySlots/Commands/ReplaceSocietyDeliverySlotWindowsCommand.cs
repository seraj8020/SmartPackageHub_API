using HubManagement.Application.DeliverySlots.DTOs;
using MediatR;

namespace HubManagement.Application.DeliverySlots.Commands
{
    public sealed record ReplaceSocietyDeliverySlotWindowsCommand(
        Guid SocietyId,
        string Role,
        IReadOnlyCollection<Guid> SocietyIds,
        ReplaceSocietyDeliverySlotWindowsRequest Request)
        : IRequest<SocietyDeliverySlotWindowsCommandResult>;
}
