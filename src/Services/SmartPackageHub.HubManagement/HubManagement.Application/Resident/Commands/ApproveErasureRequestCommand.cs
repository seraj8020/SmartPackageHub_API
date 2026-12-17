using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record ApproveErasureRequestCommand(
        Guid RequestId,
        Guid ActorUserId,
        string ActorRole,
        IReadOnlyList<Guid> ActorSocietyIds,
        string? Note) : IRequest<ErasureCommandResult>;
}
