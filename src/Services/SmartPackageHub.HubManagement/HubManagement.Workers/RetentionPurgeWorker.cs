using HubManagement.Application.Retention.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Ops.Abstractions;

namespace HubManagement.Workers
{
    /// <summary>
    /// ENG-DPDP-03: delivered-package retention anonymise/hard-delete after society window.
    /// Safe no-op while <see cref="RetentionPurgeOptions.Enabled"/> is false.
    /// Failures notify ops via <see cref="IOpsJobAlerter"/>.
    /// </summary>
    public sealed class RetentionPurgeWorker : BackgroundService
    {
        private static readonly Action<ILogger, Exception?> LogIdle =
            LoggerMessage.Define(
                LogLevel.Debug,
                new EventId(1, nameof(RetentionPurgeWorker)),
                "Retention purge worker idle (disabled).");

        private static readonly Action<ILogger, int, int, int, Exception?> LogCompleted =
            LoggerMessage.Define<int, int, int>(
                LogLevel.Information,
                new EventId(2, nameof(RetentionPurgeWorker)),
                "Retention purge worker finished: candidates={Candidates} anonymised={Anonymised} deleted={Deleted}");

        private static readonly Action<ILogger, Exception?> LogFailed =
            LoggerMessage.Define(
                LogLevel.Error,
                new EventId(3, nameof(RetentionPurgeWorker)),
                "Retention purge worker failed");

        private readonly IServiceScopeFactory _scopes;
        private readonly IOptionsMonitor<RetentionPurgeOptions> _options;
        private readonly IOpsJobAlerter _opsAlerter;
        private readonly ILogger<RetentionPurgeWorker> _logger;

        public RetentionPurgeWorker(
            IServiceScopeFactory scopes,
            IOptionsMonitor<RetentionPurgeOptions> options,
            IOpsJobAlerter opsAlerter,
            ILogger<RetentionPurgeWorker> logger)
        {
            _scopes = scopes;
            _options = options;
            _opsAlerter = opsAlerter;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var opts = _options.CurrentValue;
                var delay = TimeSpan.FromMinutes(Math.Max(5, opts.PollMinutes));

                try
                {
                    if (!opts.Enabled)
                    {
                        LogIdle(_logger, null);
                    }
                    else
                    {
                        using var scope = _scopes.CreateScope();
                        var service = scope.ServiceProvider.GetRequiredService<DeliveredPackageRetentionService>();
                        var summary = await service.RunAsync(stoppingToken).ConfigureAwait(false);
                        LogCompleted(
                            _logger,
                            summary.CandidatesFound,
                            summary.AnonymisedCount,
                            summary.HardDeletedCount,
                            null);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogFailed(_logger, ex);
                    try
                    {
                        await _opsAlerter.NotifyFailureAsync(
                                nameof(RetentionPurgeWorker),
                                "Delivered-package retention purge failed — candidates may pile up until the job recovers.",
                                ex,
                                stoppingToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception alertEx) when (alertEx is not OperationCanceledException)
                    {
                        LogFailed(_logger, alertEx);
                    }
                }

                try
                {
                    await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
