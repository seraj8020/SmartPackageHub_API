using System.Text.Json;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Storage.Abstractions;

namespace HubManagement.Application.Retention.Services
{
    /// <summary>
    /// ENG-DPDP-03: anonymise or hard-delete delivered package history after society retention window.
    /// </summary>
    public sealed class DeliveredPackageRetentionService
    {
        private static readonly Action<ILogger, int, int, int, int, Exception?> LogRunSummary =
            LoggerMessage.Define<int, int, int, int>(
                LogLevel.Information,
                new EventId(1, nameof(DeliveredPackageRetentionService)),
                "Retention purge run: societies={Societies} candidates={Candidates} anonymised={Anonymised} deleted={Deleted}");

        private static readonly Action<ILogger, Guid, Exception?> LogPackageFailed =
            LoggerMessage.Define<Guid>(
                LogLevel.Warning,
                new EventId(2, nameof(DeliveredPackageRetentionService)),
                "Retention purge failed for package {PackageId}");

        private static readonly Action<ILogger, string, Guid, Exception?> LogBlobDeleteFailed =
            LoggerMessage.Define<string, Guid>(
                LogLevel.Warning,
                new EventId(3, nameof(DeliveredPackageRetentionService)),
                "Failed deleting retention blob {StorageKey} for package {PackageId}");

        private static readonly Action<ILogger, Exception?> LogAuditSkippedNoUser =
            LoggerMessage.Define(
                LogLevel.Warning,
                new EventId(4, nameof(DeliveredPackageRetentionService)),
                "Retention purge audit skipped — no users available for AuditLog.UserId.");

        private static readonly Action<ILogger, Exception?> LogAuditSkippedNoSociety =
            LoggerMessage.Define(
                LogLevel.Warning,
                new EventId(5, nameof(DeliveredPackageRetentionService)),
                "Retention purge audit skipped — no societies available for AuditLog.SocietyId.");

        private readonly IRepository<Society> _societies;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<Delivery> _deliveries;
        private readonly IRepository<PackageDeliveryEvidence> _evidence;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<PackageReturn> _returns;
        private readonly IRepository<PackageReturnImage> _returnImages;
        private readonly IRepository<PackageCustodyHop> _hops;
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<OtpLog> _otpLogs;
        private readonly IRepository<Notification> _notifications;
        private readonly IRepository<AuthorizedCollector> _collectors;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly IRepository<User> _users;
        private readonly IParcelPhotoStore _photos;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOptionsMonitor<RetentionPurgeOptions> _options;
        private readonly ILogger<DeliveredPackageRetentionService> _logger;

        public DeliveredPackageRetentionService(
            IRepository<Society> societies,
            IRepository<Package> packages,
            IRepository<PackageIntake> intakes,
            IRepository<Delivery> deliveries,
            IRepository<PackageDeliveryEvidence> evidence,
            IRepository<PackageImage> images,
            IRepository<PackageReturn> returns,
            IRepository<PackageReturnImage> returnImages,
            IRepository<PackageCustodyHop> hops,
            IRepository<DeliverySlot> slots,
            IRepository<OtpLog> otpLogs,
            IRepository<Notification> notifications,
            IRepository<AuthorizedCollector> collectors,
            IRepository<AuditLog> auditLogs,
            IRepository<User> users,
            IParcelPhotoStore photos,
            IUnitOfWork unitOfWork,
            IOptionsMonitor<RetentionPurgeOptions> options,
            ILogger<DeliveredPackageRetentionService> logger)
        {
            _societies = societies;
            _packages = packages;
            _intakes = intakes;
            _deliveries = deliveries;
            _evidence = evidence;
            _images = images;
            _returns = returns;
            _returnImages = returnImages;
            _hops = hops;
            _slots = slots;
            _otpLogs = otpLogs;
            _notifications = notifications;
            _collectors = collectors;
            _auditLogs = auditLogs;
            _users = users;
            _photos = photos;
            _unitOfWork = unitOfWork;
            _options = options;
            _logger = logger;
        }

        public async Task<RetentionPurgeRunSummary> RunAsync(CancellationToken cancellationToken)
        {
            var opts = _options.CurrentValue;
            var startedAt = DateTime.UtcNow;
            var batchSize = Math.Clamp(opts.BatchSize <= 0 ? 100 : opts.BatchSize, 1, 1000);
            var defaultMonths = ClampMonths(opts.DefaultRetentionMonths);
            var defaultAction = NormalizeAction(opts.DefaultPostRetentionAction);

            var summary = new RetentionPurgeRunSummary
            {
                StartedAtUtc = startedAt,
                DefaultRetentionMonths = defaultMonths,
                DefaultPostRetentionAction = defaultAction,
            };

            var societies = _societies.GetAll(noTracking: true).ToList();
            summary.SocietiesScanned = societies.Count;
            var remainingBudget = batchSize;

            foreach (var society in societies)
            {
                if (remainingBudget <= 0)
                    break;

                cancellationToken.ThrowIfCancellationRequested();

                var months = society.DeliveredPackageRetentionMonths > 0
                    ? ClampMonths(society.DeliveredPackageRetentionMonths)
                    : defaultMonths;
                var action = string.IsNullOrWhiteSpace(society.DeliveredPackagePostRetentionAction)
                    ? defaultAction
                    : NormalizeAction(society.DeliveredPackagePostRetentionAction);

                var cutoff = startedAt.AddMonths(-months);
                var candidates = FindCandidates(society.Id, cutoff, remainingBudget);
                summary.CandidatesFound += candidates.Count;

                foreach (var packageId in candidates)
                {
                    if (remainingBudget <= 0)
                        break;

                    try
                    {
                        var processed = await ProcessPackageAsync(packageId, action, startedAt, cancellationToken)
                            .ConfigureAwait(false);
                        if (processed == ProcessOutcome.Anonymised)
                            summary.AnonymisedCount++;
                        else if (processed == ProcessOutcome.HardDeleted)
                            summary.HardDeletedCount++;
                        else
                            summary.SkippedCount++;

                        remainingBudget--;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        summary.ErrorCount++;
                        LogPackageFailed(_logger, packageId, ex);
                    }
                }
            }

            summary.FinishedAtUtc = DateTime.UtcNow;
            await WriteRunAuditAsync(summary, societies.FirstOrDefault()?.Id, opts, cancellationToken)
                .ConfigureAwait(false);

            LogRunSummary(
                _logger,
                summary.SocietiesScanned,
                summary.CandidatesFound,
                summary.AnonymisedCount,
                summary.HardDeletedCount,
                null);

            return summary;
        }

        private List<Guid> FindCandidates(Guid societyId, DateTime cutoffUtc, int take)
        {
            var completed = DeliveryStatus.Completed.Value;
            var deliveredAtByPackage = _deliveries
                .FetchMulti(
                    d => d.SocietyId == societyId && d.Status.Value == completed,
                    noTracking: true)
                .GroupBy(d => d.PackageId)
                .Select(g => new { PackageId = g.Key, DeliveredAt = g.Max(x => x.DeliveredAt) })
                .Where(x => x.DeliveredAt < cutoffUtc)
                .ToList();

            if (deliveredAtByPackage.Count == 0)
                return new List<Guid>();

            var eligibleIds = deliveredAtByPackage.Select(x => x.PackageId).ToHashSet();
            return _packages
                .FetchMulti(
                    p => p.SocietyId == societyId &&
                         p.RetentionPurgedAtUtc == null &&
                         (p.Status == PackageStatus.Delivered || p.Status == PackageStatus.ReturnClosed) &&
                         eligibleIds.Contains(p.Id),
                    noTracking: true)
                .OrderBy(p => p.RecievedAt)
                .Take(take)
                .Select(p => p.Id)
                .ToList();
        }

        private async Task<ProcessOutcome> ProcessPackageAsync(
            Guid packageId,
            string action,
            DateTime purgedAtUtc,
            CancellationToken cancellationToken)
        {
            var package = await _packages.GetByIdAsync(packageId).ConfigureAwait(false);
            if (package is null || package.RetentionPurgedAtUtc.HasValue)
                return ProcessOutcome.Skipped;

            if (package.Status is not (PackageStatus.Delivered or PackageStatus.ReturnClosed))
                return ProcessOutcome.Skipped;

            await DeleteBlobsForPackageAsync(packageId, cancellationToken).ConfigureAwait(false);

            if (string.Equals(action, RetentionPurgeOptions.ActionHardDelete, StringComparison.OrdinalIgnoreCase))
            {
                await HardDeletePackageAsync(package, cancellationToken).ConfigureAwait(false);
                return ProcessOutcome.HardDeleted;
            }

            AnonymisePackageGraph(package, purgedAtUtc);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ProcessOutcome.Anonymised;
        }

        private async Task DeleteBlobsForPackageAsync(Guid packageId, CancellationToken cancellationToken)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var key in _images
                         .FetchMulti(i => i.PackageId == packageId, noTracking: true)
                         .Where(i => !string.IsNullOrWhiteSpace(i.StorageKey))
                         .Select(i => i.StorageKey))
            {
                keys.Add(key);
            }

            foreach (var key in _evidence
                         .FetchMulti(e => e.PackageId == packageId, noTracking: true)
                         .Where(e => !string.IsNullOrWhiteSpace(e.StorageKey))
                         .Select(e => e.StorageKey))
            {
                keys.Add(key);
            }

            var returnIds = _returns
                .FetchMulti(r => r.PackageId == packageId, noTracking: true)
                .Select(r => r.Id)
                .ToList();
            if (returnIds.Count > 0)
            {
                foreach (var key in _returnImages
                             .FetchMulti(i => returnIds.Contains(i.ReturnId), noTracking: true)
                             .Where(i => !string.IsNullOrWhiteSpace(i.StorageKey))
                             .Select(i => i.StorageKey))
                {
                    keys.Add(key);
                }
            }

            var intake = _intakes.FetchMulti(i => i.PackageId == packageId, noTracking: true).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(intake?.DamageImagePath))
                keys.Add(intake.DamageImagePath);

            foreach (var key in keys)
            {
                try
                {
                    await _photos.DeleteAsync(key, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogBlobDeleteFailed(_logger, key, packageId, ex);
                }
            }
        }

        private void AnonymisePackageGraph(Package package, DateTime purgedAtUtc)
        {
            package.AnonymiseForRetention(purgedAtUtc);
            _packages.Update(package);

            foreach (var intake in _intakes.FetchMulti(i => i.PackageId == package.Id))
            {
                intake.ClearSensitiveData();
                _intakes.Update(intake);
            }

            foreach (var delivery in _deliveries.FetchMulti(d => d.PackageId == package.Id))
            {
                delivery.ScrubForRetention();
                _deliveries.Update(delivery);
            }

            foreach (var row in _evidence.FetchMulti(e => e.PackageId == package.Id))
            {
                row.ScrubForRetention();
                _evidence.Update(row);
            }

            foreach (var image in _images.FetchMulti(i => i.PackageId == package.Id))
            {
                image.ScrubForRetention();
                _images.Update(image);
            }

            foreach (var hop in _hops.FetchMulti(h => h.PackageId == package.Id))
            {
                hop.ScrubForRetention();
                _hops.Update(hop);
            }

            var returns = _returns.FetchMulti(r => r.PackageId == package.Id).ToList();
            foreach (var ret in returns)
            {
                ret.ScrubForRetention();
                _returns.Update(ret);
                foreach (var image in _returnImages.FetchMulti(i => i.ReturnId == ret.Id))
                {
                    image.ScrubForRetention();
                    _returnImages.Update(image);
                }
            }

            // Secondary identifiers — remove rather than leave OTP/collector PII hanging.
            _otpLogs.Remove(_otpLogs.FetchMulti(o => o.PackageId == package.Id).ToList());
            _notifications.Remove(_notifications.FetchMulti(n => n.PackageId == package.Id).ToList());
            _collectors.Remove(_collectors.FetchMulti(c => c.PackageId == package.Id).ToList());
            _slots.Remove(_slots.FetchMulti(s => s.PackageId == package.Id).ToList());
        }

        private async Task HardDeletePackageAsync(Package package, CancellationToken cancellationToken)
        {
            var packageId = package.Id;

            _evidence.Remove(_evidence.FetchMulti(e => e.PackageId == packageId).ToList());
            _images.Remove(_images.FetchMulti(i => i.PackageId == packageId).ToList());
            _hops.Remove(_hops.FetchMulti(h => h.PackageId == packageId).ToList());
            _otpLogs.Remove(_otpLogs.FetchMulti(o => o.PackageId == packageId).ToList());
            _notifications.Remove(_notifications.FetchMulti(n => n.PackageId == packageId).ToList());
            _collectors.Remove(_collectors.FetchMulti(c => c.PackageId == packageId).ToList());
            _slots.Remove(_slots.FetchMulti(s => s.PackageId == packageId).ToList());

            var returns = _returns.FetchMulti(r => r.PackageId == packageId).ToList();
            foreach (var ret in returns)
                _returnImages.Remove(_returnImages.FetchMulti(i => i.ReturnId == ret.Id).ToList());
            _returns.Remove(returns);

            // Clear OTP FK on deliveries before deleting OTP rows already removed above.
            foreach (var delivery in _deliveries.FetchMulti(d => d.PackageId == packageId))
            {
                delivery.ScrubForRetention();
                _deliveries.Update(delivery);
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            _deliveries.Remove(_deliveries.FetchMulti(d => d.PackageId == packageId).ToList());
            _intakes.Remove(_intakes.FetchMulti(i => i.PackageId == packageId).ToList());
            _packages.Delete(package);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task WriteRunAuditAsync(
            RetentionPurgeRunSummary summary,
            Guid? fallbackSocietyId,
            RetentionPurgeOptions opts,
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

            if (actorUserId == Guid.Empty)
            {
                LogAuditSkippedNoUser(_logger, null);
                return;
            }

            var societyId = fallbackSocietyId
                ?? _societies.GetAll(noTracking: true)
                    .OrderBy(s => s.Id)
                    .Select(s => s.Id)
                    .FirstOrDefault();
            if (societyId == Guid.Empty)
            {
                LogAuditSkippedNoSociety(_logger, null);
                return;
            }

            var runId = Guid.NewGuid();
            var details = JsonSerializer.Serialize(new
            {
                summary.StartedAtUtc,
                summary.FinishedAtUtc,
                summary.SocietiesScanned,
                summary.CandidatesFound,
                summary.AnonymisedCount,
                summary.HardDeletedCount,
                summary.SkippedCount,
                summary.ErrorCount,
                summary.DefaultRetentionMonths,
                summary.DefaultPostRetentionAction,
            });

            _auditLogs.Insert(AuditLog.Create(
                societyId,
                actorUserId,
                "RetentionPurgeRun",
                runId,
                "DeliveredPackageRetentionPurge",
                summary.FinishedAtUtc ?? DateTime.UtcNow,
                details));

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        private static int ClampMonths(int months) => Math.Clamp(months, 12, 24);

        private static string NormalizeAction(string? action) =>
            string.Equals(action, RetentionPurgeOptions.ActionHardDelete, StringComparison.OrdinalIgnoreCase)
                ? RetentionPurgeOptions.ActionHardDelete
                : RetentionPurgeOptions.ActionAnonymise;

        private enum ProcessOutcome
        {
            Skipped,
            Anonymised,
            HardDeleted,
        }
    }
}
