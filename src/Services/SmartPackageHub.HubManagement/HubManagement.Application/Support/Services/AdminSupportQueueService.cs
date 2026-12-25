using HubManagement.Application.Support.DTOs;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Services
{
    public sealed class AdminSupportQueueService
    {
        private readonly IRepository<SupportRequest> _tickets;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly SupportTicketSlaService _sla;
        private readonly IUnitOfWork _unitOfWork;

        public AdminSupportQueueService(
            IRepository<SupportRequest> tickets,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Society> societies,
            IRepository<Resident> residents,
            IRepository<AuditLog> auditLogs,
            SupportTicketSlaService sla,
            IUnitOfWork unitOfWork)
        {
            _tickets = tickets;
            _rights = rights;
            _societies = societies;
            _residents = residents;
            _auditLogs = auditLogs;
            _sla = sla;
            _unitOfWork = unitOfWork;
        }

        public async Task<IReadOnlyList<AdminSupportQueueItemDto>> ListAsync(
            IReadOnlyCollection<Guid>? societyScope,
            Guid? societyId,
            CancellationToken cancellationToken)
        {
            var societies = await _societies.ListAsync(noTracking: true, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var societyNames = societies.ToDictionary(item => item.Id, item => item.Name);
            var societyZones = societies.ToDictionary(item => item.Id, item => item.TimeZoneId);

            var tickets = await ListTicketsAsync(societyScope, societyId, cancellationToken).ConfigureAwait(false);
            var rights = await ListRightsAsync(societyScope, societyId, cancellationToken).ConfigureAwait(false);

            var residentIds = tickets.Select(item => item.ResidentId)
                .Concat(rights.Select(item => item.ResidentId))
                .Distinct()
                .ToList();
            var residents = residentIds.Count == 0
                ? []
                : await _residents.ListAsync(item => residentIds.Contains(item.Id), noTracking: true, cancellationToken)
                    .ConfigureAwait(false);
            var residentNames = residents.ToDictionary(item => item.Id, item => item.FullName);

            var items = new List<AdminSupportQueueItemDto>();
            foreach (var ticket in tickets)
            {
                societyZones.TryGetValue(ticket.SocietyId, out var zone);
                var linked = rights.FirstOrDefault(item => item.Id == ticket.LinkedRightsRequestId)
                    ?? await _sla.FindLinkedRightsAsync(ticket).ConfigureAwait(false);
                var dto = SupportRequestMapper.ToDto(ticket, zone, _sla.RightsSlaDays, linked);
                residentNames.TryGetValue(ticket.ResidentId, out var residentName);
                societyNames.TryGetValue(ticket.SocietyId, out var societyName);
                items.Add(ToQueueItem(dto, societyName, residentName));
            }

            foreach (var request in rights)
            {
                residentNames.TryGetValue(request.ResidentId, out var residentName);
                societyNames.TryGetValue(request.SocietyId, out var societyName);
                items.Add(ToRightsItem(request, societyName, residentName));
            }

            return items
                .OrderBy(item => string.Equals(item.SlaStatus, SupportSlaState.Breached, StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(item => item.ResolutionDueAtUtc ?? DateTime.MaxValue)
                .ToList();
        }

        public async Task<SupportCommandResult> RecordFirstResponseAsync(
            Guid ticketId,
            Guid actorUserId,
            IReadOnlyCollection<Guid>? societyScope,
            CancellationToken cancellationToken)
        {
            return await MutateAsync(
                    ticketId,
                    actorUserId,
                    societyScope,
                    "SupportFirstResponse",
                    ticket => ticket.RecordFirstResponse(),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<SupportCommandResult> ResolveAsync(
            Guid ticketId,
            Guid actorUserId,
            IReadOnlyCollection<Guid>? societyScope,
            CancellationToken cancellationToken)
        {
            return await MutateAsync(
                    ticketId,
                    actorUserId,
                    societyScope,
                    "SupportResolved",
                    ticket => ticket.Resolve(),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<SupportCommandResult> MutateAsync(
            Guid ticketId,
            Guid actorUserId,
            IReadOnlyCollection<Guid>? societyScope,
            string action,
            Action<SupportRequest> mutate,
            CancellationToken cancellationToken)
        {
            var ticket = await _tickets.GetByIdAsync(ticketId).ConfigureAwait(false);
            if (ticket is null)
                return SupportCommandResult.NotFound("Support ticket was not found.");
            if (societyScope is not null && !societyScope.Contains(ticket.SocietyId))
                return SupportCommandResult.Fail("Society access required.");

            try
            {
                mutate(ticket);
            }
            catch (InvalidOperationException ex)
            {
                return SupportCommandResult.Fail(ex.Message);
            }

            _auditLogs.Insert(AuditLog.Create(
                ticket.SocietyId,
                actorUserId,
                nameof(SupportRequest),
                ticket.Id,
                action,
                DateTime.UtcNow,
                ticket.ReferenceCode));
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var society = await _societies.GetByIdAsync(ticket.SocietyId).ConfigureAwait(false);
            var linked = await _sla.FindLinkedRightsAsync(ticket).ConfigureAwait(false);
            return SupportCommandResult.Ok(
                SupportRequestMapper.ToDto(ticket, society?.TimeZoneId, _sla.RightsSlaDays, linked),
                "Support ticket updated.");
        }

        private async Task<IReadOnlyList<SupportRequest>> ListTicketsAsync(
            IReadOnlyCollection<Guid>? societyScope,
            Guid? societyId,
            CancellationToken cancellationToken)
        {
            if (societyId.HasValue && societyId.Value != Guid.Empty)
            {
                if (societyScope is not null && !societyScope.Contains(societyId.Value))
                    return [];
                return await _tickets.ListAsync(
                        item => item.SocietyId == societyId.Value,
                        noTracking: true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            if (societyScope is null)
            {
                return await _tickets.ListAsync(noTracking: true, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            var ids = societyScope.ToList();
            return await _tickets.ListAsync(
                    item => ids.Contains(item.SocietyId),
                    noTracking: true,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<IReadOnlyList<DataSubjectRightsRequest>> ListRightsAsync(
            IReadOnlyCollection<Guid>? societyScope,
            Guid? societyId,
            CancellationToken cancellationToken)
        {
            if (societyId.HasValue && societyId.Value != Guid.Empty)
            {
                if (societyScope is not null && !societyScope.Contains(societyId.Value))
                    return [];
                return await _rights.ListAsync(
                        item => item.SocietyId == societyId.Value,
                        noTracking: true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            if (societyScope is null)
            {
                return await _rights.ListAsync(noTracking: true, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            var ids = societyScope.ToList();
            return await _rights.ListAsync(
                    item => ids.Contains(item.SocietyId),
                    noTracking: true,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private static AdminSupportQueueItemDto ToQueueItem(
            SupportRequestDto dto,
            string? societyName,
            string? residentName) =>
            new()
            {
                Id = dto.Id,
                Kind = "Support",
                SocietyId = dto.SocietyId,
                SocietyName = societyName ?? string.Empty,
                ResidentId = dto.ResidentId,
                ResidentName = residentName,
                Reference = dto.ReferenceCode,
                Subject = dto.Subject,
                Status = dto.Status,
                Priority = dto.Priority,
                SlaKind = dto.SlaKind,
                RequestedAtUtc = dto.RequestedAtUtc,
                FirstResponseDueAtUtc = dto.FirstResponseDueAtUtc,
                ResolutionDueAtUtc = dto.ResolutionDueAtUtc,
                FirstResponseSla = dto.FirstResponseSla,
                ResolutionSla = dto.ResolutionSla,
                SlaStatus = dto.SlaStatus,
                CanRecordFirstResponse = dto.FirstRespondedAtUtc is null &&
                    !string.Equals(dto.Status, "Resolved", StringComparison.OrdinalIgnoreCase),
                CanResolve = !string.Equals(dto.Status, "Resolved", StringComparison.OrdinalIgnoreCase),
            };

        private static AdminSupportQueueItemDto ToRightsItem(
            DataSubjectRightsRequest request,
            string? societyName,
            string? residentName)
        {
            var now = DateTime.UtcNow;
            var closed = request.Status is DataSubjectRightsRequest.StatusDone or DataSubjectRightsRequest.StatusRejected;
            var acknowledgedAt = request.AcknowledgedAtUtc ?? request.StartedAtUtc;
            var acknowledgeDue = request.AcknowledgeDueAtUtc ?? request.RequestedAtUtc.AddDays(2);
            var firstResponse = SupportSlaState.ForClock(
                acknowledgeDue,
                acknowledgedAt ?? (closed ? request.CompletedAtUtc ?? request.DecidedAtUtc : null),
                now,
                paused: false);
            var resolution = SupportSlaState.ForClock(
                request.SlaDueAtUtc,
                closed ? request.CompletedAtUtc ?? request.DecidedAtUtc ?? now : null,
                now,
                request.IsSlaPaused);
            if (!closed && !request.IsSlaPaused && request.SlaRemainingMinutes() <= 0)
                resolution = SupportSlaState.Breached;
            if (!closed && !acknowledgedAt.HasValue && request.IsAcknowledgementOverdue(now))
                firstResponse = SupportSlaState.Breached;
            var overall = SupportSlaState.Overall(firstResponse, resolution);

            return new AdminSupportQueueItemDto
            {
                Id = request.Id,
                Kind = "Rights",
                SocietyId = request.SocietyId,
                SocietyName = societyName ?? string.Empty,
                ResidentId = request.ResidentId,
                ResidentName = residentName,
                Reference = request.RequestType,
                Subject = $"{request.RequestType} rights request",
                Status = request.Status,
                Priority = "Rights",
                SlaKind = SupportSlaPolicy.KindRights,
                RequestedAtUtc = request.RequestedAtUtc,
                FirstResponseDueAtUtc = acknowledgeDue,
                ResolutionDueAtUtc = request.SlaDueAtUtc,
                FirstResponseSla = firstResponse,
                ResolutionSla = resolution,
                SlaStatus = overall,
                CanRecordFirstResponse = false,
                CanResolve = false,
            };
        }
    }
}
