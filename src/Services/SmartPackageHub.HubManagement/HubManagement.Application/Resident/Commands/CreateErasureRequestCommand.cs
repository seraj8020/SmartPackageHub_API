using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record CreateErasureRequestCommand(
        Guid ResidentId,
        bool Confirmed,
        string? SessionToken) : IRequest<ErasureCommandResult>;
}
