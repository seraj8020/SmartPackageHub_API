using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetResidentOverdueReminderDismissalsQueryHandler
        : IRequestHandler<GetResidentOverdueReminderDismissalsQuery, IReadOnlyList<ResidentOverdueReminderDismissalDto>>
    {
        private readonly IRepository<Package> _packages;

        public GetResidentOverdueReminderDismissalsQueryHandler(
            IRepository<Package> packages)
        {
            _packages = packages;
        }

        public async Task<IReadOnlyList<ResidentOverdueReminderDismissalDto>> Handle(
            GetResidentOverdueReminderDismissalsQuery request,
            CancellationToken cancellationToken)
        {
            var packages = await _packages.ListAsync(
                package =>
                    package.ResidentId == request.ResidentId &&
                    package.OverdueReminderDismissedAtUtc.HasValue,
                noTracking: true,
                cancellationToken).ConfigureAwait(false);

            return packages
                .Select(package => new ResidentOverdueReminderDismissalDto(
                    package.Id,
                    package.OverdueReminderDismissedAtUtc!.Value))
                .ToArray();
        }
    }
}
