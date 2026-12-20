using System.Text.Json;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.Retention.Services
{
    /// <summary>
    /// Deletes pickup OTP rows after post-delivery grace and unused expired OTPs.
    /// </summary>
    public sealed class OtpRetentionPurgeService
    {
        private static readonly Action<ILogger, int, int, int, Exception?> LogRunSummary =
            LoggerMessage.Define<int, int, int>(
                LogLevel.Information,
                new EventId(1, nameof(OtpRetentionPurgeService)),
                "OTP retention purge: postDelivery={PostDelivery} expiredUnused={Expired} errors={Errors}");

        private readonly IRepository<OtpLog> _otpLogs;
        private readonly IRepository<Delivery> _deliveries;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly IRepository<User> _users;
        private readonly IRepository<Society> _societies;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOptionsMonitor<OtpRetentionPurgeOptions> _options;
        private readonly ILogger<OtpRetentionPurgeService> _logger;

        public OtpRetentionPurgeService(
            IRepository<OtpLog> otpLogs,
            IRepository<Delivery> deliveries,
            IRepository<Package> packages,
            IRepository<AuditLog> auditLogs,
            IRepository<User> users,
            IRepository<Society> societies,
            IUnitOfWork unitOfWork,
            IOptionsMonitor<OtpRetentionPurgeOptions> options,
            ILogger<OtpRetentionPurgeService> logger)
        {
            _otpLogs = otpLogs;
            _deliveries = deliveries;
            _packages = packages;
            _auditLogs = auditLogs;
            _users = users;
            _societies = societies;
            _unitOfWork = unitOfWork;
            _options = options;
            _logger = logger;
        }

        public async Task<OtpRetentionPurgeRunSummary> RunAsync(CancellationToken cancellationToken)
        {
            var opts = _options.CurrentValue;
            var startedAt = DateTime.UtcNow;
            var graceDays = Math.Clamp(opts.PostDeliveryGraceDays <= 0 ? 7 : opts.PostDeliveryGraceDays, 1, 90);
            var batchSize = Math.Clamp(opts.BatchSize <= 0 ? 500 : opts.BatchSize, 1, 5000);
            var deliveryCutoff = startedAt.AddDays(-graceDays);

            var summary = new OtpRetentionPurgeRunSummary
            {
                StartedAtUtc = startedAt,
                PostDeliveryGraceDays = graceDays,
            };

            var idsToDelete = CollectCandidateIds(startedAt, deliveryCutoff, batchSize, summary);
            summary.CandidatesFound = idsToDelete.Count;

            if (idsToDelete.Count == 0)
            {
                summary.FinishedAtUtc = DateTime.UtcNow;
                await WriteRunAuditAsync(summary, opts, cancellationToken).ConfigureAwait(false);
                LogRunSummary(_logger, 0, 0, 0, null);
                return summary;
            }

            try
            {
                summary.DeletedCount = await DeleteOtpBatchAsync(idsToDelete, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
                summary.ErrorCount++;
                throw;
            }

            summary.FinishedAtUtc = DateTime.UtcNow;
            await WriteRunAuditAsync(summary, opts, cancellationToken).ConfigureAwait(false);
            LogRunSummary(
                _logger,
                summary.PostDeliveryCandidates,
                summary.ExpiredUnusedCandidates,
                summary.ErrorCount,
                null);
            return summary;
        }

        private HashSet<Guid> CollectCandidateIds(
            DateTime startedAt,
            DateTime deliveryCutoff,
            int batchSize,
            OtpRetentionPurgeRunSummary summary)
        {
            var idsToDelete = new HashSet<Guid>();
            var completed = DeliveryStatus.Completed.Value;

            var expiredUnused = _otpLogs
                .FetchMulti(
                    log => !log.IsUsed && log.Expiry != null && log.Expiry.Value < startedAt,
                    noTracking: true)
                .OrderBy(log => log.Expiry!.Value)
                .Take(batchSize)
                .Select(log => log.Id)
                .ToList();
            foreach (var id in expiredUnused)
                idsToDelete.Add(id);
            summary.ExpiredUnusedCandidates = expiredUnused.Count;

            if (idsToDelete.Count >= batchSize)
                return idsToDelete;

            var remaining = batchSize - idsToDelete.Count;
            var deliveredPackageIds = _deliveries
                .FetchMulti(
                    d => d.Status.Value == completed && d.DeliveredAt < deliveryCutoff,
                    noTracking: true)
                .Select(d => d.PackageId)
                .Distinct()
                .ToList();
            if (deliveredPackageIds.Count == 0)
                return idsToDelete;

            var eligiblePackageIds = _packages
                .FetchMulti(
                    p => deliveredPackageIds.Contains(p.Id) &&
                         (p.Status == PackageStatus.Delivered ||
                          p.Status == PackageStatus.ReturnClosed),
                    noTracking: true)
                .Select(p => p.Id)
                .ToHashSet();

            var postDeliveryOtps = _otpLogs
                .FetchMulti(
                    log => eligiblePackageIds.Contains(log.PackageId) && log.Purpose == "Pickup",
                    noTracking: true)
                .OrderBy(log => log.Id)
                .Take(remaining)
                .Select(log => log.Id)
                .ToList();
            foreach (var id in postDeliveryOtps)
                idsToDelete.Add(id);
            summary.PostDeliveryCandidates = postDeliveryOtps.Count;
            return idsToDelete;
        }

        private async Task<int> DeleteOtpBatchAsync(
            HashSet<Guid> idsToDelete,
            CancellationToken cancellationToken)
        {
            // Clear Delivery.OtpLogId FKs before delete (do not scrub delivery notes).
            var linkedDeliveries = _deliveries
                .FetchMulti(d => d.OtpLogId != null && idsToDelete.Contains(d.OtpLogId.Value))
                .ToList();
            foreach (var delivery in linkedDeliveries)
            {
                delivery.ClearOtpLogLink();
                _deliveries.Update(delivery);
            }

            if (linkedDeliveries.Count > 0)
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var rows = _otpLogs.FetchMulti(log => idsToDelete.Contains(log.Id)).ToList();
            // Never log token values — count only.
            _otpLogs.Remove(rows);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return rows.Count;
        }

        private async Task WriteRunAuditAsync(
            OtpRetentionPurgeRunSummary summary,
            OtpRetentionPurgeOptions opts,
            CancellationToken cancellationToken)
        {
            var actorUserId = opts.AuditActorUserId
                ?? _users.GetAll(noTracking: true)
                    .Where(u => u.Role.Type == RoleType.PlatformAdmin)
                    .Select(u => u.Id)
                    .FirstOrDefault();
            if (actorUserId == Guid.Empty)
            {
                actorUserId = _users.GetAll(noTracking: true)
                    .OrderBy(u => u.Id)
                    .Select(u => u.Id)
                    .FirstOrDefault();
            }

            var societyId = _societies.GetAll(noTracking: true)
                .OrderBy(s => s.Id)
                .Select(s => s.Id)
                .FirstOrDefault();
            if (actorUserId == Guid.Empty || societyId == Guid.Empty)
                return;

            var details = JsonSerializer.Serialize(new
            {
                summary.StartedAtUtc,
                summary.FinishedAtUtc,
                summary.PostDeliveryGraceDays,
                summary.CandidatesFound,
                summary.PostDeliveryCandidates,
                summary.ExpiredUnusedCandidates,
                summary.DeletedCount,
                summary.ErrorCount,
                TokensLogged = false,
            });

            _auditLogs.Insert(AuditLog.Create(
                societyId,
                actorUserId,
                "OtpRetentionPurgeRun",
                Guid.NewGuid(),
                "PickupOtpRetentionPurge",
                summary.FinishedAtUtc ?? DateTime.UtcNow,
                details));
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
