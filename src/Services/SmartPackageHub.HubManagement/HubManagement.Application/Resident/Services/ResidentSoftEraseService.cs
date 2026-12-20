using System.Text.Json;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Services
{
    public sealed class ResidentSoftEraseService
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<User> _users;
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly ResidentSessionStore _sessions;
        private readonly ResidentOperationalPiiPurgeService _pii;
        private readonly IUnitOfWork _unitOfWork;

        public ResidentSoftEraseService(
            IRepository<Resident> residents,
            IRepository<User> users,
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<AuditLog> auditLogs,
            ResidentSessionStore sessions,
            ResidentOperationalPiiPurgeService pii,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _users = users;
            _requests = requests;
            _auditLogs = auditLogs;
            _sessions = sessions;
            _pii = pii;
            _unitOfWork = unitOfWork;
        }

        public static DataSubjectErasureRequestDto ToDto(
            DataSubjectErasureRequest request,
            string? reasonSummary = null,
            Resident? resident = null)
        {
            ArgumentNullException.ThrowIfNull(request);
            return new DataSubjectErasureRequestDto
            {
                Id = request.Id,
                ResidentId = request.ResidentId,
                SocietyId = request.SocietyId,
                Status = request.Status,
                Origin = request.Origin,
                RequiresSocietyApproval = request.RequiresSocietyApproval,
                ApprovalReasonCode = request.ApprovalReasonCode,
                ApprovalReasonSummary = reasonSummary
                    ?? SummarizeReason(request.ApprovalReasonCode),
                SlaPaused = request.IsSlaPaused,
                RequestedAtUtc = request.RequestedAtUtc,
                SlaPausedAtUtc = request.SlaPausedAtUtc,
                SlaResumedAtUtc = request.SlaResumedAtUtc,
                DecidedAtUtc = request.DecidedAtUtc,
                DecisionNote = request.DecisionNote,
                CompletedAtUtc = request.CompletedAtUtc,
                ResidentDisplayName = resident?.FullName,
                ResidentUnit = resident is null
                    ? null
                    : $"{resident.TowerWing} · {resident.Unit?.Value}".Trim(' ', '·'),
            };
        }

        public static string SummarizeReason(string code) => code switch
        {
            DataSubjectErasureRequest.ReasonActiveLiveSociety =>
                "Resident is an active member of a live society — society approval required.",
            DataSubjectErasureRequest.ReasonResidentInactive =>
                "Resident already removed or inactive — no society approval.",
            DataSubjectErasureRequest.ReasonSocietyOffboarded =>
                "Society is fully offboarded — processor may proceed.",
            DataSubjectErasureRequest.ReasonRetentionPurge =>
                "Legally required purge after retention expiry — no society approval.",
            _ => code,
        };

        public async Task CompleteSoftEraseAsync(
            DataSubjectErasureRequest request,
            Guid actorUserId,
            string auditAction,
            string? sessionToken,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var tracked = await _requests.GetByIdAsync(request.Id).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Erase request was not found for completion.");
            var resident = await _residents.GetByIdAsync(tracked.ResidentId).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Resident was not found for erase.");

            resident.ApplySoftErasure(tracked.Id);
            var user = await _users.GetByIdAsync(resident.UserId).ConfigureAwait(false);
            user?.ApplySoftErasure(tracked.Id);
            tracked.MarkCompleted();

            _auditLogs.Insert(AuditLog.Create(
                tracked.SocietyId,
                actorUserId == Guid.Empty ? resident.UserId : actorUserId,
                nameof(DataSubjectErasureRequest),
                tracked.Id,
                auditAction,
                DateTime.UtcNow,
                JsonSerializer.Serialize(new
                {
                    tracked.ResidentId,
                    Status = tracked.Status,
                    tracked.ApprovalReasonCode,
                    SoftErase = true,
                })));

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var purge = await _pii.PurgeResidentAsync(resident.Id, cancellationToken).ConfigureAwait(false);
            _auditLogs.Insert(AuditLog.Create(
                tracked.SocietyId,
                actorUserId == Guid.Empty ? resident.UserId : actorUserId,
                nameof(DataSubjectErasureRequest),
                tracked.Id,
                "ResidentOperationalPiiPurged",
                DateTime.UtcNow,
                JsonSerializer.Serialize(new
                {
                    tracked.ResidentId,
                    purge.PackagesAnonymised,
                    purge.PackagesRedactedInFlight,
                    purge.SupportTicketsScrubbed,
                    AuditResidue = "ids-and-timestamps",
                })));
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            // Admin approve and self-erase both force every device off this resident.
            await _sessions.InvalidateAllSessionsForResidentAsync(resident.Id, cancellationToken)
                .ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(sessionToken))
            {
                await _sessions.RemoveSessionAsync(sessionToken, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        public void WriteAudit(
            DataSubjectErasureRequest request,
            Guid actorUserId,
            string action,
            string? extra = null)
        {
            ArgumentNullException.ThrowIfNull(request);
            _auditLogs.Insert(AuditLog.Create(
                request.SocietyId,
                actorUserId,
                nameof(DataSubjectErasureRequest),
                request.Id,
                action,
                DateTime.UtcNow,
                extra));
        }
    }
}
