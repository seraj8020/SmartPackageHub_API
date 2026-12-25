using AutoMapper;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Storage.Abstractions;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetResidentDamagePhotoUrlQueryHandler
        : QueryHandler<GetResidentDamagePhotoUrlQuery, DamagePhotoUrlDto?>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IParcelPhotoStore _photos;
        private readonly SensitiveAuditWriter _audit;

        public GetResidentDamagePhotoUrlQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<Package> packages,
            IRepository<PackageIntake> intakes,
            IParcelPhotoStore photos,
            SensitiveAuditWriter audit) : base(mapper)
        {
            _residents = residents;
            _packages = packages;
            _intakes = intakes;
            _photos = photos;
            _audit = audit;
        }

        protected override async Task<DamagePhotoUrlDto?> HandleAsync(GetResidentDamagePhotoUrlQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return null;

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package is null || package.ResidentId != resident.Id)
                return null;

            var intake = (await _intakes.ListAsync(
                    i => i.PackageId == package.Id && i.IsDamaged,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false))
                .OrderByDescending(i => i.ScannedAt)
                .FirstOrDefault();

            if (intake is null || string.IsNullOrWhiteSpace(intake.DamageImagePath))
                return null;

            var (url, expires) = await ResidentDamagePhotoUrls.ResolveAsync(
                    _photos,
                    resident.Id,
                    package.Id,
                    intake.DamageImagePath).ConfigureAwait(false);

            if (url is not null)
            {
                await _audit.WriteAsync(
                    package.SocietyId,
                    resident.UserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoSignedUrlIssued,
                    new { kind = "damage", signed = expires is not null },
                    CancellationToken.None).ConfigureAwait(false);
            }

            return new DamagePhotoUrlDto
            {
                DamagePhotoUrl = url,
                DamagePhotoExpiresAtUtc = expires,
            };
        }
    }
}
