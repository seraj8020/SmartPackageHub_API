using HubManagement.Application.Analytics.Services;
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
        private readonly SensitiveAuditWriter _audit;

        public SaveResidentConsentCommandHandler(
            IRepository<Resident> residents,
            IRepository<ConsentLog> consentLogs,
            ResidentConsentService consent,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _consentLogs = consentLogs;
            _consent = consent;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<SaveResidentConsentResult> Handle(
            SaveResidentConsentCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var consent = request.Consent ?? throw new ArgumentNullException(nameof(request));

            var validationError = _consent.ValidateAcceptance(consent, required: false);
            if (validationError is not null)
                return new SaveResidentConsentResult(false, validationError, null);

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new SaveResidentConsentResult(false, "Resident was not found.", null);

            try
            {
                var previous = await _consent.GetLatestLogAsync(resident.Id, cancellationToken)
                    .ConfigureAwait(false);

                if (!consent.CoreService && (previous is null || !previous.CoreServiceAccepted))
                {
                    return new SaveResidentConsentResult(
                        false,
                        "Accept core mailroom consent before changing optional consents.",
                        null);
                }

                if (previous is not null
                    && previous.CoreServiceAccepted == consent.CoreService
                    && previous.MarketingAccepted == consent.Marketing
                    && previous.AnalyticsAccepted == consent.Analytics
                    && string.Equals(previous.NoticeVersion, consent.NoticeVersion?.Trim(), StringComparison.Ordinal)
                    && string.Equals(previous.PolicyVersion, consent.PolicyVersion?.Trim(), StringComparison.Ordinal))
                {
                    var unchanged = await _consent.GetStatusAsync(resident.Id, cancellationToken)
                        .ConfigureAwait(false);
                    return new SaveResidentConsentResult(true, "Consent unchanged.", unchanged);
                }

                var action = ResidentConsentService.ResolveAction(previous, consent.CoreService);
                var log = ResidentConsentService.CreateLog(
                    resident.Id,
                    resident.UserId,
                    resident.SocietyId,
                    consent,
                    DateTime.UtcNow,
                    action);
                _consentLogs.Insert(log);

                var auditAction = string.Equals(action, ConsentLog.ActionWithdraw, StringComparison.Ordinal)
                    ? SensitiveAuditActions.ConsentWithdrawn
                    : SensitiveAuditActions.ConsentAccepted;
                _audit.Stage(
                    resident.SocietyId,
                    resident.UserId,
                    nameof(ConsentLog),
                    log.Id,
                    auditAction,
                    new
                    {
                        action,
                        core = consent.CoreService,
                        marketing = consent.Marketing,
                        analytics = consent.Analytics,
                    });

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
