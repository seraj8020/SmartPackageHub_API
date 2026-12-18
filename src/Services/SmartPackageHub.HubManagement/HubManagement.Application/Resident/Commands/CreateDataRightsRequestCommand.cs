using HubManagement.Application.HubResidents.DTOs;
using MediatR;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed record CreateDataRightsRequestCommand(
        Guid ResidentId,
        CreateDataRightsRequestDto Body,
        string? SessionToken)
        : IRequest<DataRightsCommandResult>;
}
