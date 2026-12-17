using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Immutable record of a resident accepting (or updating) mailroom / optional consents.
    /// </summary>
    public sealed class ConsentLog : EntityBase, IAggregateRoot
    {
        public Guid ResidentId { get; private set; }
        public Guid UserId { get; private set; }
        public Guid SocietyId { get; private set; }
        public DateTime AcceptedAtUtc { get; private set; }
        public string Channel { get; private set; } = string.Empty;
        public string NoticeVersion { get; private set; } = string.Empty;
        public string PolicyVersion { get; private set; } = string.Empty;
        public bool CoreServiceAccepted { get; private set; }
        public bool MarketingAccepted { get; private set; }
        public bool AnalyticsAccepted { get; private set; }

        private ConsentLog()
        {
        }

        private ConsentLog(
            Guid residentId,
            Guid userId,
            Guid societyId,
            DateTime acceptedAtUtc,
            string channel,
            string noticeVersion,
            string policyVersion,
            bool coreServiceAccepted,
            bool marketingAccepted,
            bool analyticsAccepted)
        {
            ResidentId = residentId;
            UserId = userId;
            SocietyId = societyId;
            AcceptedAtUtc = acceptedAtUtc;
            Channel = channel;
            NoticeVersion = noticeVersion;
            PolicyVersion = policyVersion;
            CoreServiceAccepted = coreServiceAccepted;
            MarketingAccepted = marketingAccepted;
            AnalyticsAccepted = analyticsAccepted;
        }

        public static ConsentLog Create(
            Guid residentId,
            Guid userId,
            Guid societyId,
            DateTime acceptedAtUtc,
            string channel,
            string noticeVersion,
            string policyVersion,
            bool coreServiceAccepted,
            bool marketingAccepted,
            bool analyticsAccepted)
        {
            if (residentId == Guid.Empty)
                throw new ArgumentException("Resident is required.", nameof(residentId));
            if (userId == Guid.Empty)
                throw new ArgumentException("User is required.", nameof(userId));
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));
            if (!coreServiceAccepted)
                throw new ArgumentException("Core mailroom consent is required.", nameof(coreServiceAccepted));

            var normalisedChannel = NormaliseChannel(channel);
            if (string.IsNullOrWhiteSpace(noticeVersion))
                throw new ArgumentException("Notice version is required.", nameof(noticeVersion));
            if (string.IsNullOrWhiteSpace(policyVersion))
                throw new ArgumentException("Policy version is required.", nameof(policyVersion));

            return new ConsentLog(
                residentId,
                userId,
                societyId,
                acceptedAtUtc,
                normalisedChannel,
                noticeVersion.Trim(),
                policyVersion.Trim(),
                coreServiceAccepted: true,
                marketingAccepted,
                analyticsAccepted);
        }

        public static string NormaliseChannel(string channel)
        {
            if (string.Equals(channel, "Web", StringComparison.OrdinalIgnoreCase))
                return "Web";
            if (string.Equals(channel, "Mobile", StringComparison.OrdinalIgnoreCase))
                return "Mobile";
            throw new ArgumentException("Channel must be Web or Mobile.", nameof(channel));
        }
    }
}
