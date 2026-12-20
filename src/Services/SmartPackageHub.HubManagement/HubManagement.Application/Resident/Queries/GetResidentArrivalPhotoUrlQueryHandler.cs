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
    public sealed class GetResidentArrivalPhotoUrlQueryHandler
        : QueryHandler<GetResidentArrivalPhotoUrlQuery, ArrivalPhotoUrlDto?>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageImage> _images;
        private readonly IParcelPhotoStore _photos;
        private readonly SensitiveAuditWriter _audit;

        public GetResidentArrivalPhotoUrlQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<Package> packages,
            IRepository<PackageImage> images,
            IParcelPhotoStore photos,
            SensitiveAuditWriter audit) : base(mapper)
        {
            _residents = residents;
            _packages = packages;
            _images = images;
            _photos = photos;
            _audit = audit;
        }

        protected override async Task<ArrivalPhotoUrlDto?> HandleAsync(GetResidentArrivalPhotoUrlQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return null;

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package is null || package.ResidentId != resident.Id)
                return null;

            var image = ResidentArrivalPhotoLookup.FindForPackage(_images, package.Id);
            if (image is null)
                return null;

            var (url, expires) = await ResidentArrivalPhotoUrls.ResolveAsync(
                    _photos,
                    resident.Id,
                    package.Id,
                    image.StorageKey).ConfigureAwait(false);

            if (url is not null)
            {
                await _audit.WriteAsync(
                    package.SocietyId,
                    resident.UserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoSignedUrlIssued,
                    new { kind = "arrival", signed = expires is not null },
                    CancellationToken.None).ConfigureAwait(false);
            }

            return new ArrivalPhotoUrlDto
            {
                ArrivalPhotoUrl = url,
                ArrivalPhotoExpiresAtUtc = expires,
            };
        }
    }
}
