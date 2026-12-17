using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Workers
{
    /// <summary>
    /// Placeholder for post-retention automated erase (Origin=RetentionPurge, no society approval).
    /// Safe no-op while <see cref="RetentionPurgeOptions.Enabled"/> is false.
    /// </summary>
    public sealed class RetentionPurgeWorker : BackgroundService
    {
        private static readonly Action<ILogger, Exception?> LogIdle =
            LoggerMessage.Define(
                LogLevel.Debug,
                new EventId(1, nameof(RetentionPurgeWorker)),
                "Retention purge worker idle (disabled or no candidates).");

        private readonly IServiceScopeFactory _scopes;
        private readonly IOptionsMonitor<RetentionPurgeOptions> _options;
        private readonly ILogger<RetentionPurgeWorker> _logger;

        public RetentionPurgeWorker(
            IServiceScopeFactory scopes,
            IOptionsMonitor<RetentionPurgeOptions> options,
            ILogger<RetentionPurgeWorker> logger)
        {
            _scopes = scopes;
            _options = options;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var opts = _options.CurrentValue;
                var delay = TimeSpan.FromMinutes(Math.Max(5, opts.PollMinutes));
                if (!opts.Enabled)
                {
                    LogIdle(_logger, null);
                }
                else
                {
                    // ENG-DPDP-03: scan retention-expired candidates and create
                    // DataSubjectErasureRequest with Origin=RetentionPurge.
                    using var scope = _scopes.CreateScope();
                    LogIdle(_logger, null);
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
