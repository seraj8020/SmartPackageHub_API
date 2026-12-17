using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetResidentConsentStatusQueryHandler
        : IRequestHandler<GetResidentConsentStatusQuery, ResidentConsentStatusDto?>
    {
        private readonly IRepository<Resident> _residents;
        private readonly ResidentConsentService _consent;

        public GetResidentConsentStatusQueryHandler(
            IRepository<Resident> residents,
            ResidentConsentService consent)
        {
            _residents = residents;
            _consent = consent;
        }

        public async Task<ResidentConsentStatusDto?> Handle(
            GetResidentConsentStatusQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return null;

            return await _consent.GetStatusAsync(request.ResidentId, cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
