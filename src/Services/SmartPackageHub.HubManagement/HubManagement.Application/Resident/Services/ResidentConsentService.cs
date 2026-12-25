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
            var latest = await GetLatestLogAsync(residentId, cancellationToken).ConfigureAwait(false);
            var active = IsActiveCoreConsent(latest);

            return new ResidentConsentStatusDto(
                !active,
                _options.NoticeVersion,
                _options.PolicyVersion,
                latest?.NoticeVersion,
                latest?.PolicyVersion,
                _options.PrivacyPolicyUrl,
                latest?.CoreServiceAccepted == true,
                latest?.MarketingAccepted == true,
                latest?.AnalyticsAccepted == true,
                latest?.Action);
        }

        public async Task<bool> HasActiveCoreConsentAsync(
            Guid residentId,
            CancellationToken cancellationToken)
        {
            var latest = await GetLatestLogAsync(residentId, cancellationToken).ConfigureAwait(false);
            return IsActiveCoreConsent(latest);
        }

        public string? ValidateAcceptance(ResidentConsentAcceptanceDto? consent, bool required)
        {
            if (consent is null)
                return required ? "Accept the mailroom privacy notice to continue." : null;

            if (required && !consent.CoreService)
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

        public static string ResolveAction(ConsentLog? previous, bool coreServiceAccepted)
        {
            if (!coreServiceAccepted)
                return ConsentLog.ActionWithdraw;
            if (previous is null || !previous.CoreServiceAccepted)
                return ConsentLog.ActionAccept;
            return ConsentLog.ActionUpdate;
        }

        public static ConsentLog CreateLog(
            Guid residentId,
            Guid userId,
            Guid societyId,
            ResidentConsentAcceptanceDto consent,
            DateTime acceptedAtUtc,
            string action = ConsentLog.ActionAccept)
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
                consent.Analytics,
                action);
        }

        public async Task<ConsentLog?> GetLatestLogAsync(
            Guid residentId,
            CancellationToken cancellationToken)
        {
            var logs = await _consentLogs
                .ListAsync(
                    log => log.ResidentId == residentId,
                    noTracking: true,
                    cancellationToken)
                .ConfigureAwait(false);

            return logs
                .OrderByDescending(log => log.AcceptedAtUtc)
                .FirstOrDefault();
        }

        public Task<ConsentLog?> GetLatestCoreAcceptanceAsync(
            Guid residentId,
            CancellationToken cancellationToken) =>
            GetLatestLogAsync(residentId, cancellationToken);

        private bool IsActiveCoreConsent(ConsentLog? latest) =>
            latest is not null
            && latest.CoreServiceAccepted
            && string.Equals(latest.NoticeVersion, _options.NoticeVersion, StringComparison.Ordinal)
            && string.Equals(latest.PolicyVersion, _options.PolicyVersion, StringComparison.Ordinal);
    }
}
