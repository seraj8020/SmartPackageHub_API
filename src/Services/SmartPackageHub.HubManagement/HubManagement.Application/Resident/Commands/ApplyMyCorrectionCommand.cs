using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    /// <summary>Resident applies their own verified correction payload and closes the request.</summary>
    public sealed record ApplyMyCorrectionCommand(
        Guid ResidentId,
        Guid RequestId,
        string? FullName,
        string? PhoneNumber,
        string? TowerWing,
        string? FlatNumber)
        : IRequest<DataRightsCommandResult>;
}
