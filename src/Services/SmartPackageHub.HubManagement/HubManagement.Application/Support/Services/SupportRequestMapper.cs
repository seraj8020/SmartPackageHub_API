using HubManagement.Application.Support.DTOs;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.Support.Services
{
    public static class SupportRequestMapper
    {
        public static SupportRequestDto ToDto(
            SupportRequest row,
            string? timeZoneId,
            int rightsSlaDays,
            DataSubjectRightsRequest? linkedRights,
            DateTime? nowUtc = null)
        {
            ArgumentNullException.ThrowIfNull(row);
            var now = nowUtc ?? DateTime.UtcNow;
            var priority = string.IsNullOrWhiteSpace(row.Priority)
                ? SupportRequest.PriorityFromUrgency(row.Urgency)
                : row.Priority;
            var rights = SupportSlaPolicy.IsRightsTicket(row.Topic, row.Subject)
                || string.Equals(row.SlaKind, SupportSlaPolicy.KindRights, StringComparison.OrdinalIgnoreCase);
            var slaKind = rights ? SupportSlaPolicy.KindRights : SupportSlaPolicy.KindSupport;
            var firstDue = row.FirstResponseDueAtUtc;
            var resolutionDue = row.ResolutionDueAtUtc;
            if (!firstDue.HasValue || !resolutionDue.HasValue)
            {
                var computed = ComputeDue(row.RequestedAtUtc, priority, rights, timeZoneId, rightsSlaDays, linkedRights);
                firstDue ??= computed.FirstDue;
                resolutionDue ??= computed.ResolutionDue;
            }

            if (linkedRights is not null && rights)
                resolutionDue = linkedRights.SlaDueAtUtc;

            var paused = linkedRights?.IsSlaPaused == true;
            var firstState = SupportSlaState.ForClock(firstDue, row.FirstRespondedAtUtc, now, paused);
            var resolutionState = SupportSlaState.ForClock(resolutionDue, row.ResolvedAtUtc, now, paused);

            return new SupportRequestDto
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                ResidentId = row.ResidentId,
                ReferenceCode = row.ReferenceCode,
                Subject = row.Subject,
                Category = row.Topic,
                Urgency = row.Urgency,
                Message = row.Message,
                Status = row.Status,
                SupportEmail = row.SupportEmail,
                RequestedAtUtc = row.RequestedAtUtc,
                Priority = priority,
                SlaKind = slaKind,
                FirstResponseDueAtUtc = firstDue,
                ResolutionDueAtUtc = resolutionDue,
                FirstRespondedAtUtc = row.FirstRespondedAtUtc,
                ResolvedAtUtc = row.ResolvedAtUtc,
                LinkedRightsRequestId = row.LinkedRightsRequestId ?? linkedRights?.Id,
                FirstResponseSla = firstState,
                ResolutionSla = resolutionState,
                SlaStatus = SupportSlaState.Overall(firstState, resolutionState),
                FirstResponseTarget = rights ? RightsTarget(rightsSlaDays) : FirstResponseLabel(priority),
                ResolutionTarget = rights ? RightsTarget(rightsSlaDays) : ResolutionLabel(priority),
            };
        }

        public static (DateTime FirstDue, DateTime ResolutionDue) ComputeDue(
            DateTime requestedAtUtc,
            string priority,
            bool rights,
            string? timeZoneId,
            int rightsSlaDays,
            DataSubjectRightsRequest? linkedRights)
        {
            if (rights)
            {
                var due = linkedRights?.SlaDueAtUtc ?? requestedAtUtc.AddDays(Math.Clamp(rightsSlaDays, 1, 365));
                return (due, due);
            }

            var firstHours = SupportSlaPolicy.FirstResponseBusinessHours(priority);
            var resolutionHours = SupportSlaPolicy.ResolutionBusinessHours(priority);
            return (
                SupportSlaClock.AddBusinessHours(requestedAtUtc, firstHours, timeZoneId),
                SupportSlaClock.AddBusinessHours(requestedAtUtc, resolutionHours, timeZoneId));
        }

        private static string FirstResponseLabel(string priority) =>
            priority switch
            {
                "P1" => "4 business hours",
                "P3" => "2 business days",
                _ => "1 business day",
            };

        private static string ResolutionLabel(string priority) =>
            priority switch
            {
                "P1" => "1 business day",
                "P3" => "5 business days",
                _ => "3 business days",
            };

        private static string RightsTarget(int rightsSlaDays) =>
            $"US-SPH-10 rights SLA ({Math.Clamp(rightsSlaDays, 1, 365)} calendar days)";
    }
}
