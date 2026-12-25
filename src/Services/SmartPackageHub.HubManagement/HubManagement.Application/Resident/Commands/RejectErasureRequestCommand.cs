using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record RejectErasureRequestCommand(
        Guid RequestId,
        Guid ActorUserId,
        string ActorRole,
        IReadOnlyList<Guid> ActorSocietyIds,
        string? Note) : IRequest<ErasureCommandResult>;
}
