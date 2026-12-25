using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.Support.Services
{
    public sealed class SupportTicketSlaService
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly DataRightsOptions _rightsOptions;

        public SupportTicketSlaService(
            IRepository<DataSubjectRightsRequest> rights,
            IOptions<DataRightsOptions> rightsOptions)
        {
            ArgumentNullException.ThrowIfNull(rightsOptions);
            _rights = rights;
            _rightsOptions = rightsOptions.Value;
        }

        public int RightsSlaDays => Math.Clamp(_rightsOptions.SlaDays, 1, 365);

        public async Task ApplyAsync(SupportRequest ticket, Society society)
        {
            ArgumentNullException.ThrowIfNull(ticket);
            ArgumentNullException.ThrowIfNull(society);

            var priority = SupportRequest.PriorityFromUrgency(ticket.Urgency);
            var rights = SupportSlaPolicy.IsRightsTicket(ticket.Topic, ticket.Subject);
            var linked = rights ? await FindOpenRightsAsync(ticket.ResidentId).ConfigureAwait(false) : null;
            var due = SupportRequestMapper.ComputeDue(
                ticket.RequestedAtUtc,
                priority,
                rights,
                society.TimeZoneId,
                RightsSlaDays,
                linked);

            ticket.ApplySla(
                priority,
                rights ? SupportSlaPolicy.KindRights : SupportSlaPolicy.KindSupport,
                due.FirstDue,
                due.ResolutionDue,
                linked?.Id);
        }

        public async Task<DataSubjectRightsRequest?> FindLinkedRightsAsync(SupportRequest ticket)
        {
            ArgumentNullException.ThrowIfNull(ticket);
            if (ticket.LinkedRightsRequestId.HasValue)
            {
                var linked = await _rights.GetByIdAsync(ticket.LinkedRightsRequestId.Value).ConfigureAwait(false);
                if (linked is not null)
                    return linked;
            }

            if (!SupportSlaPolicy.IsRightsTicket(ticket.Topic, ticket.Subject) &&
                !string.Equals(ticket.SlaKind, SupportSlaPolicy.KindRights, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return await FindOpenRightsAsync(ticket.ResidentId).ConfigureAwait(false);
        }

        private async Task<DataSubjectRightsRequest?> FindOpenRightsAsync(Guid residentId)
        {
            var rows = await _rights.ListAsync(
                    item => item.ResidentId == residentId &&
                        (item.Status == DataSubjectRightsRequest.StatusOpen ||
                         item.Status == DataSubjectRightsRequest.StatusInProgress),
                    noTracking: true)
                .ConfigureAwait(false);

            return rows
                .OrderByDescending(item => item.RequestedAtUtc)
                .FirstOrDefault();
        }
    }
}
