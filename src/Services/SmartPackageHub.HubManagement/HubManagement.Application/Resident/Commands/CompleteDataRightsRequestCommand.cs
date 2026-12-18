using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record CompleteDataRightsRequestCommand(
        Guid RequestId,
        Guid ActorUserId,
        string Role,
        IReadOnlyList<Guid> SocietyIds,
        string? Note,
        string? FullName,
        string? PhoneNumber,
        string? TowerWing,
        string? FlatNumber)
        : IRequest<DataRightsCommandResult>;
}
