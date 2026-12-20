using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record AcknowledgeDataRightsRequestCommand(
        Guid RequestId,
        Guid ActorUserId,
        string Role,
        IReadOnlyList<Guid> SocietyIds)
        : IRequest<DataRightsCommandResult>;
}
