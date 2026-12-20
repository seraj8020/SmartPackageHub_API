using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Immutable record of a resident accepting, updating, or withdrawing mailroom / optional consents.
    /// </summary>
    public sealed class ConsentLog : EntityBase, IAggregateRoot
    {
        public const string ActionAccept = "Accept";
        public const string ActionUpdate = "Update";
        public const string ActionWithdraw = "Withdraw";

        public Guid ResidentId { get; private set; }
        public Guid UserId { get; private set; }
        public Guid SocietyId { get; private set; }
        public DateTime AcceptedAtUtc { get; private set; }
        public string Channel { get; private set; } = string.Empty;
        public string NoticeVersion { get; private set; } = string.Empty;
        public string PolicyVersion { get; private set; } = string.Empty;
        public string Action { get; private set; } = ActionAccept;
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
            string action,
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
            Action = action;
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
            bool analyticsAccepted,
            string action = ActionAccept)
        {
            if (residentId == Guid.Empty)
                throw new ArgumentException("Resident is required.", nameof(residentId));
            if (userId == Guid.Empty)
                throw new ArgumentException("User is required.", nameof(userId));
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));

            var normalisedAction = NormaliseAction(action);
            if (!coreServiceAccepted &&
                !string.Equals(normalisedAction, ActionWithdraw, StringComparison.Ordinal))
            {
                throw new ArgumentException("Core mailroom consent is required.", nameof(coreServiceAccepted));
            }

            if (coreServiceAccepted &&
                string.Equals(normalisedAction, ActionWithdraw, StringComparison.Ordinal))
            {
                throw new ArgumentException("A withdraw must turn core consent off.", nameof(action));
            }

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
                normalisedAction,
                coreServiceAccepted,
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

        public static string NormaliseAction(string? action)
        {
            if (string.Equals(action, ActionAccept, StringComparison.OrdinalIgnoreCase))
                return ActionAccept;
            if (string.Equals(action, ActionUpdate, StringComparison.OrdinalIgnoreCase))
                return ActionUpdate;
            if (string.Equals(action, ActionWithdraw, StringComparison.OrdinalIgnoreCase))
                return ActionWithdraw;
            throw new ArgumentException("Action must be Accept, Update, or Withdraw.", nameof(action));
        }
    }
}
