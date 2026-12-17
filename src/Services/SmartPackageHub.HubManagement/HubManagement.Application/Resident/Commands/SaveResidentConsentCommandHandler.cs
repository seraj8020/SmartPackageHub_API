using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class SaveResidentConsentCommandHandler
        : IRequestHandler<SaveResidentConsentCommand, SaveResidentConsentResult>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<ConsentLog> _consentLogs;
        private readonly ResidentConsentService _consent;
        private readonly IUnitOfWork _unitOfWork;

        public SaveResidentConsentCommandHandler(
            IRepository<Resident> residents,
            IRepository<ConsentLog> consentLogs,
            ResidentConsentService consent,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _consentLogs = consentLogs;
            _consent = consent;
            _unitOfWork = unitOfWork;
        }

        public async Task<SaveResidentConsentResult> Handle(
            SaveResidentConsentCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var consent = request.Consent ?? throw new ArgumentNullException(nameof(request));

            var validationError = _consent.ValidateAcceptance(consent, required: true);
            if (validationError is not null)
                return new SaveResidentConsentResult(false, validationError, null);

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new SaveResidentConsentResult(false, "Resident was not found.", null);

            try
            {
                var log = ResidentConsentService.CreateLog(
                    resident.Id,
                    resident.UserId,
                    resident.SocietyId,
                    consent,
                    DateTime.UtcNow);
                _consentLogs.Insert(log);
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ArgumentException ex)
            {
                return new SaveResidentConsentResult(false, ex.Message, null);
            }

            var status = await _consent.GetStatusAsync(resident.Id, cancellationToken)
                .ConfigureAwait(false);
            return new SaveResidentConsentResult(true, "Consent recorded.", status);
        }
    }
}
