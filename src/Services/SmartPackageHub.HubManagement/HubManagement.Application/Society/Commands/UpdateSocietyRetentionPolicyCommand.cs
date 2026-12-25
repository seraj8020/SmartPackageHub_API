using HubManagement.Application.Societies.DTOs;
using SmartPackageHub.Applications.Abstractions.Commands;

namespace HubManagement.Application.Societies.Commands
{
    public sealed record UpdateSocietyRetentionPolicyCommand(
        Guid SocietyId,
        int DeliveredPackageRetentionMonths,
        string DeliveredPackagePostRetentionAction) : IUpdateCommand<SocietyCommandResult>;
}
