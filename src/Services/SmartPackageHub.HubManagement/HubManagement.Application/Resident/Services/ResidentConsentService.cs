using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.HubResidents.Services
{
    public sealed class ResidentConsentService
    {
        private readonly IRepository<ConsentLog> _consentLogs;
        private readonly ConsentNoticeOptions _options;

        public ResidentConsentService(
            IRepository<ConsentLog> consentLogs,
            IOptions<ConsentNoticeOptions> options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _consentLogs = consentLogs;
            _options = options.Value;
        }

        public ConsentNoticeDto CurrentNotice =>
            new(
                _options.NoticeVersion,
                _options.PolicyVersion,
                _options.PrivacyPolicyUrl);

        public async Task<ResidentConsentStatusDto> GetStatusAsync(
            Guid residentId,
            CancellationToken cancellationToken)
        {
            var latest = await GetLatestCoreAcceptanceAsync(residentId, cancellationToken)
                .ConfigureAwait(false);
            var required = latest is null
                || !string.Equals(latest.NoticeVersion, _options.NoticeVersion, StringComparison.Ordinal)
                || !string.Equals(latest.PolicyVersion, _options.PolicyVersion, StringComparison.Ordinal);

            return new ResidentConsentStatusDto(
                required,
                _options.NoticeVersion,
                _options.PolicyVersion,
                latest?.NoticeVersion,
                latest?.PolicyVersion,
                _options.PrivacyPolicyUrl);
        }

        public string? ValidateAcceptance(ResidentConsentAcceptanceDto? consent, bool required)
        {
            if (consent is null)
                return required ? "Accept the mailroom privacy notice to continue." : null;

            if (!consent.CoreService)
                return "Core mailroom / service consent is required.";

            try
            {
                _ = ConsentLog.NormaliseChannel(consent.Channel);
            }
            catch (ArgumentException)
            {
                return "Channel must be Web or Mobile.";
            }

            if (!string.Equals(consent.NoticeVersion?.Trim(), _options.NoticeVersion, StringComparison.Ordinal)
                || !string.Equals(consent.PolicyVersion?.Trim(), _options.PolicyVersion, StringComparison.Ordinal))
            {
                return "The privacy notice has been updated. Please review and accept the latest version.";
            }

            return null;
        }

        public static ConsentLog CreateLog(
            Guid residentId,
            Guid userId,
            Guid societyId,
            ResidentConsentAcceptanceDto consent,
            DateTime acceptedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(consent);
            return ConsentLog.Create(
                residentId,
                userId,
                societyId,
                acceptedAtUtc,
                consent.Channel,
                consent.NoticeVersion,
                consent.PolicyVersion,
                consent.CoreService,
                consent.Marketing,
                consent.Analytics);
        }

        public async Task<ConsentLog?> GetLatestCoreAcceptanceAsync(
            Guid residentId,
            CancellationToken cancellationToken)
        {
            var logs = await _consentLogs
                .ListAsync(
                    log => log.ResidentId == residentId && log.CoreServiceAccepted,
                    noTracking: true,
                    cancellationToken)
                .ConfigureAwait(false);

            return logs
                .OrderByDescending(log => log.AcceptedAtUtc)
                .FirstOrDefault();
        }
    }
}
