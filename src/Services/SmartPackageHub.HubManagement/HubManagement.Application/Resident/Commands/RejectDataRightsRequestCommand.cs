using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record RejectDataRightsRequestCommand(
        Guid RequestId,
        Guid ActorUserId,
        string Role,
        IReadOnlyList<Guid> SocietyIds,
        string? Note)
        : IRequest<DataRightsCommandResult>;
}
