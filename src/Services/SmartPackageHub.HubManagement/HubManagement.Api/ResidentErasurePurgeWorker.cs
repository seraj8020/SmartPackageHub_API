using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.HubManagement.Infrastructure;

namespace SmartPackageHub.HubManagement.Api;

public sealed class ResidentErasurePurgeWorker : BackgroundService
{
    private static readonly Action<ILogger, Exception?> LogPurgeFailed =
        LoggerMessage.Define(LogLevel.Error, new EventId(1, nameof(ResidentErasurePurgeWorker)), "Resident erasure retention purge run failed.");
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ResidentErasurePurgeWorker> _logger;

    public ResidentErasurePurgeWorker(IServiceScopeFactory scopes, ILogger<ResidentErasurePurgeWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeDueRequestsAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPurgeFailed(_logger, ex);
            }

            try { await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task PurgeDueRequestsAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var dueIds = await db.ResidentErasureRequests.AsNoTracking()
            .Where(x => x.Status == "Retention" && x.RetentionEndsAtUtc <= DateTime.UtcNow)
            .OrderBy(x => x.RetentionEndsAtUtc).Select(x => x.Id).Take(100)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var id in dueIds)
        {
            var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using var transactionDisposal = transaction.ConfigureAwait(false);
            var claimed = await db.ResidentErasureRequests
                .Where(x => x.Id == id && x.Status == "Retention" && x.RetentionEndsAtUtc <= DateTime.UtcNow)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, "Purging"), cancellationToken)
                .ConfigureAwait(false);
            if (claimed == 0)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }
            var request = await db.ResidentErasureRequests.SingleAsync(x => x.Id == id, cancellationToken).ConfigureAwait(false);
            var resident = await db.Residents.SingleOrDefaultAsync(x => x.Id == request.ResidentId, cancellationToken).ConfigureAwait(false);
            if (resident is null)
            {
                request.ReleasePurgeClaim();
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            try
            {
                await Controllers.ResidentErasureOperations.EraseResidentDataAsync(db, resident, request, cancellationToken)
                    .ConfigureAwait(false);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                throw;
            }
        }
    }
}
