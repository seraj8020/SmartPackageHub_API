using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using SmartPackageHub.Common.Services.Storage.Abstractions;
using SmartPackageHub.HubManagement.Infrastructure;

namespace HubManagement.Workers;

/// <summary>Removes intake and proof-of-delivery media after their delivered-package retention windows.</summary>
public sealed class DeliveredPhotoRetentionWorker : BackgroundService
{
    private static readonly Action<ILogger, Exception?> LogBatchFailed =
        LoggerMessage.Define(LogLevel.Error, new EventId(1, nameof(DeliveredPhotoRetentionWorker)), "Delivered photo retention batch failed.");
    private static readonly Action<ILogger, Guid, Exception?> LogImagePurgeFailed =
        LoggerMessage.Define<Guid>(LogLevel.Warning, new EventId(2, nameof(DeliveredPhotoRetentionWorker)), "Failed to purge retained intake photo {ImageId}.");
    private static readonly Action<ILogger, Guid, Exception?> LogEvidencePurgeFailed =
        LoggerMessage.Define<Guid>(LogLevel.Warning, new EventId(3, nameof(DeliveredPhotoRetentionWorker)), "Failed to purge retained delivery evidence {EvidenceId}.");
    private static readonly Action<ILogger, string, Guid, Guid, Guid?, string, Exception?> LogDryRunCandidate =
        LoggerMessage.Define<string, Guid, Guid, Guid?, string>(LogLevel.Information, new EventId(5, nameof(DeliveredPhotoRetentionWorker)), "Dry-run photo candidate. Type={PhotoType}, PhotoRecordId={PhotoRecordId}, PackageId={PackageId}, ResidentId={ResidentId}, StorageKey={StorageKey}.");
    private static readonly Action<ILogger, int, int, int, bool, Exception?> LogBatchCompleted =
        LoggerMessage.Define<int, int, int, bool>(LogLevel.Information, new EventId(4, nameof(DeliveredPhotoRetentionWorker)), "Delivered photo retention batch complete. Deleted={Deleted}, Skipped={Skipped}, Failed={Failed}, DryRun={DryRun}.");

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DeliveredPhotoRetentionWorker> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public DeliveredPhotoRetentionWorker(IServiceScopeFactory scopes, ILogger<DeliveredPhotoRetentionWorker> logger,
        IConfiguration configuration, IHostEnvironment environment)
    {
        _scopes = scopes;
        _logger = logger;
        _configuration = configuration;
        _environment = environment;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await PurgeBatchAsync(stoppingToken).ConfigureAwait(false); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) when (ex is not OperationCanceledException) { LogBatchFailed(_logger, ex); }
            try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task PurgeBatchAsync(CancellationToken cancellationToken)
    {
        var arrivalDays = Math.Max(1, _configuration.GetValue("PhotoRetention:ArrivalAndDamageDays", 90));
        var podDays = Math.Max(1, _configuration.GetValue("PhotoRetention:PodDays", 180));
        var batchSize = Math.Clamp(_configuration.GetValue("PhotoRetention:BatchSize", 100), 1, 1000);
        var dryRun = !_environment.IsProduction() && _configuration.GetValue("PhotoRetention:DryRun", false);
        var now = DateTime.UtcNow;
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var photos = scope.ServiceProvider.GetRequiredService<IParcelPhotoStore>();
        var arrivals = await PurgeArrivalPhotosAsync(db, photos, now.AddDays(-arrivalDays), batchSize, dryRun, cancellationToken)
            .ConfigureAwait(false);
        var evidence = await PurgeDeliveryEvidenceAsync(db, photos, now.AddDays(-podDays), batchSize, dryRun, cancellationToken)
            .ConfigureAwait(false);
        LogBatchCompleted(_logger,
            arrivals.Deleted + evidence.Deleted,
            arrivals.Skipped + evidence.Skipped,
            arrivals.Failed + evidence.Failed,
            dryRun,
            null);
    }

    private async Task<(int Deleted, int Skipped, int Failed)> PurgeArrivalPhotosAsync(
        HubDbContext db,
        IParcelPhotoStore photos,
        DateTime deliveredBefore,
        int batchSize,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        var skipped = 0;
        var failed = 0;
        var failedIds = new HashSet<Guid>();
        while (true)
        {
            var arrivals = await (from image in db.PackageImages.AsNoTracking()
                join package in db.Packages.AsNoTracking() on image.PackageId equals package.Id
                where package.Status == PackageStatus.Delivered && !failedIds.Contains(image.Id)
                let deliveredAt = db.Deliveries.Where(d => d.PackageId == package.Id && d.Status.Value == "Completed")
                    .Select(d => (DateTime?)d.DeliveredAt).Max()
                where deliveredAt != null && deliveredAt <= deliveredBefore
                orderby deliveredAt
                select new { image.Id, image.IntakeId, image.StorageKey, image.Kind, PackageId = package.Id, package.ResidentId })
                .Take(batchSize).ToListAsync(cancellationToken).ConfigureAwait(false);
            if (arrivals.Count == 0) break;
            if (dryRun)
            {
                foreach (var image in arrivals)
                    LogDryRunCandidate(_logger, image.Kind, image.Id, image.PackageId, image.ResidentId, image.StorageKey, null);
                skipped += arrivals.Count;
                break;
            }

            foreach (var image in arrivals)
            {
                try
                {
                    await photos.DeleteAsync(image.StorageKey, cancellationToken).ConfigureAwait(false);
                    if (string.Equals(image.Kind, "Damage", StringComparison.OrdinalIgnoreCase))
                    {
                        await db.PackageIntakes
                            .Where(x => x.Id == image.IntakeId && x.DamageImagePath == image.StorageKey)
                            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.DamageImagePath, (string?)null), cancellationToken)
                            .ConfigureAwait(false);
                    }
                    await db.PackageImages.Where(x => x.Id == image.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                    deleted++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Google.GoogleApiException or DbException or DbUpdateException)
                {
                    failed++;
                    failedIds.Add(image.Id);
                    LogImagePurgeFailed(_logger, image.Id, ex);
                }
            }
        }

        return (deleted, skipped, failed);
    }

    private async Task<(int Deleted, int Skipped, int Failed)> PurgeDeliveryEvidenceAsync(
        HubDbContext db,
        IParcelPhotoStore photos,
        DateTime deliveredBefore,
        int batchSize,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        var skipped = 0;
        var failed = 0;
        var failedIds = new HashSet<Guid>();
        while (true)
        {
            var evidence = await (from item in db.PackageDeliveryEvidence.AsNoTracking()
                join package in db.Packages.AsNoTracking() on item.PackageId equals package.Id
                join delivery in db.Deliveries.AsNoTracking() on item.DeliveryId equals delivery.Id
                where package.Status == PackageStatus.Delivered && delivery.Status.Value == "Completed"
                    && delivery.DeliveredAt <= deliveredBefore && !failedIds.Contains(item.Id)
                orderby delivery.DeliveredAt
                select new { item.Id, item.StorageKey, item.Kind, PackageId = package.Id, package.ResidentId })
                .Take(batchSize).ToListAsync(cancellationToken).ConfigureAwait(false);
            if (evidence.Count == 0) break;
            if (dryRun)
            {
                foreach (var item in evidence)
                    LogDryRunCandidate(_logger, item.Kind, item.Id, item.PackageId, item.ResidentId, item.StorageKey, null);
                skipped += evidence.Count;
                break;
            }

            foreach (var item in evidence)
            {
                try
                {
                    await photos.DeleteAsync(item.StorageKey, cancellationToken).ConfigureAwait(false);
                    await db.PackageDeliveryEvidence.Where(x => x.Id == item.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                    deleted++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Google.GoogleApiException or DbException or DbUpdateException)
                {
                    failed++;
                    failedIds.Add(item.Id);
                    LogEvidencePurgeFailed(_logger, item.Id, ex);
                }
            }
        }

        return (deleted, skipped, failed);
    }
}
