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
    /// Purges pickup OTP rows after post-delivery grace and unused expired OTPs.
    /// Failures notify ops via <see cref="IOpsJobAlerter"/> (no silent pile-up).
    /// </summary>
    public sealed class OtpRetentionPurgeWorker : BackgroundService
    {
        private static readonly Action<ILogger, Exception?> LogIdle =
            LoggerMessage.Define(
                LogLevel.Debug,
                new EventId(1, nameof(OtpRetentionPurgeWorker)),
                "OTP retention purge worker idle (disabled).");

        private static readonly Action<ILogger, int, int, Exception?> LogCompleted =
            LoggerMessage.Define<int, int>(
                LogLevel.Information,
                new EventId(2, nameof(OtpRetentionPurgeWorker)),
                "OTP retention purge finished: candidates={Candidates} deleted={Deleted}");

        private static readonly Action<ILogger, Exception?> LogFailed =
            LoggerMessage.Define(
                LogLevel.Error,
                new EventId(3, nameof(OtpRetentionPurgeWorker)),
                "OTP retention purge worker failed");

        private readonly IServiceScopeFactory _scopes;
        private readonly IOptionsMonitor<OtpRetentionPurgeOptions> _options;
        private readonly IOpsJobAlerter _opsAlerter;
        private readonly ILogger<OtpRetentionPurgeWorker> _logger;

        public OtpRetentionPurgeWorker(
            IServiceScopeFactory scopes,
            IOptionsMonitor<OtpRetentionPurgeOptions> options,
            IOpsJobAlerter opsAlerter,
            ILogger<OtpRetentionPurgeWorker> logger)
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
                        var service = scope.ServiceProvider.GetRequiredService<OtpRetentionPurgeService>();
                        var summary = await service.RunAsync(stoppingToken).ConfigureAwait(false);
                        LogCompleted(_logger, summary.CandidatesFound, summary.DeletedCount, null);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogFailed(_logger, ex);
                    try
                    {
                        await _opsAlerter.NotifyFailureAsync(
                                nameof(OtpRetentionPurgeWorker),
                                "Pickup OTP retention purge failed — OTP rows may pile up until the job recovers.",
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
