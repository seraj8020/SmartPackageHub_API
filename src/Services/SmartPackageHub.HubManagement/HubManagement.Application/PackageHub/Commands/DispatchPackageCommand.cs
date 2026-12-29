using HubManagement.Application.PackageHub.DTOs;
using SmartPackageHub.Applications.Abstractions.Commands;

namespace HubManagement.Application.PackageHub.Commands
{
    public sealed record DispatchPackageCommand(Guid packageId, Guid StaffUserId = default)
        : ICreateCommand<PackageCommandResult>;
}
