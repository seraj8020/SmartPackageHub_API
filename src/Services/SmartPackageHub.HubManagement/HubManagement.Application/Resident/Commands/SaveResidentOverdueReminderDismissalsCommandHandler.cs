using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class SaveResidentOverdueReminderDismissalsCommandHandler
        : IRequestHandler<SaveResidentOverdueReminderDismissalsCommand,
            IReadOnlyList<ResidentOverdueReminderDismissalDto>>
    {
        private readonly IRepository<Package> _packages;
        private readonly IUnitOfWork _unitOfWork;

        public SaveResidentOverdueReminderDismissalsCommandHandler(
            IRepository<Package> packages,
            IUnitOfWork unitOfWork)
        {
            _packages = packages;
            _unitOfWork = unitOfWork;
        }

        public async Task<IReadOnlyList<ResidentOverdueReminderDismissalDto>> Handle(
            SaveResidentOverdueReminderDismissalsCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var packageIds = request.PackageIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray();
            if (packageIds.Length == 0)
                return Array.Empty<ResidentOverdueReminderDismissalDto>();

            var residentPackages = await _packages.ListAsync(
                package => package.ResidentId == request.ResidentId && packageIds.Contains(package.Id),
                noTracking: false,
                cancellationToken).ConfigureAwait(false);
            if (residentPackages.Count == 0)
                return Array.Empty<ResidentOverdueReminderDismissalDto>();

            var dismissedAtUtc = DateTime.UtcNow;
            foreach (var package in residentPackages)
            {
                package.DismissOverdueReminder(dismissedAtUtc);
            }
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var savedPackages = await _packages.ListAsync(
                package =>
                    package.ResidentId == request.ResidentId &&
                    packageIds.Contains(package.Id),
                noTracking: true,
                cancellationToken).ConfigureAwait(false);
            return savedPackages
                .Where(package => package.OverdueReminderDismissedAtUtc.HasValue)
                .Select(package => new ResidentOverdueReminderDismissalDto(
                    package.Id,
                    package.OverdueReminderDismissedAtUtc!.Value))
                .ToArray();
        }
    }
}
