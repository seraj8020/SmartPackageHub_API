using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Ops.Abstractions;

namespace SmartPackageHub.HubManagement.Api.Diagnostics;

/// <summary>
/// Alerts ops when health checks stay unhealthy or HTTP 5xx responses spike.
/// A separate compose watcher covers the case where this process is no longer running.
/// </summary>
public sealed class OpsMonitorWorker : BackgroundService
{
    private readonly HealthCheckService _healthChecks;
    private readonly OperationalErrorCounter _errors;
    private readonly IOpsJobAlerter _alerter;
    private readonly IOptionsMonitor<OpsJobAlertOptions> _options;
    private static readonly Action<ILogger, Exception?> LogCheckFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, nameof(OpsMonitorWorker)),
            "Ops monitor check failed.");

    private readonly ILogger<OpsMonitorWorker> _logger;
    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private int _consecutiveHealthFailures;
    private DateTime _lastHealthAlertUtc = DateTime.MinValue;
    private DateTime _lastSpikeAlertUtc = DateTime.MinValue;

    /// <summary>Creates the monitor.</summary>
    public OpsMonitorWorker(
        HealthCheckService healthChecks,
        OperationalErrorCounter errors,
        IOpsJobAlerter alerter,
        IOptionsMonitor<OpsJobAlertOptions> options,
        ILogger<OpsMonitorWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(healthChecks);
        ArgumentNullException.ThrowIfNull(errors);
        ArgumentNullException.ThrowIfNull(alerter);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _healthChecks = healthChecks;
        _errors = errors;
        _alerter = alerter;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            var delay = TimeSpan.FromSeconds(Math.Max(5, options.MonitorPollSeconds));
            try
            {
                await CheckAsync(options, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogCheckFailed(_logger, ex);
            }

            try
            {
                await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task CheckAsync(OpsJobAlertOptions options, CancellationToken cancellationToken)
    {
        var report = await _healthChecks.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
        if (report.Status == HealthStatus.Healthy)
        {
            _consecutiveHealthFailures = 0;
        }
        else
        {
            _consecutiveHealthFailures++;
        }

        var now = DateTime.UtcNow;
        var grace = TimeSpan.FromSeconds(Math.Max(0, options.StartupGraceSeconds));
        var cooldown = TimeSpan.FromMinutes(Math.Max(1, options.AlertCooldownMinutes));
        if (now - _startedUtc >= grace &&
            OpsAlertGate.ShouldAlertHealth(
                _consecutiveHealthFailures,
                options.HealthFailureThreshold,
                now,
                _lastHealthAlertUtc,
                cooldown))
        {
            _lastHealthAlertUtc = now;
            await _alerter.NotifyFailureAsync(
                "healthz",
                $"Health checks stayed {report.Status} for {_consecutiveHealthFailures} checks.",
                null,
                cancellationToken).ConfigureAwait(false);
        }

        var window = TimeSpan.FromMinutes(Math.Max(1, options.ErrorSpikeWindowMinutes));
        var recentErrors = _errors.CountSince(window);
        if (OpsAlertGate.ShouldAlertErrorSpike(
                recentErrors,
                options.ErrorSpikeThreshold,
                now,
                _lastSpikeAlertUtc,
                cooldown))
        {
            _lastSpikeAlertUtc = now;
            await _alerter.NotifyFailureAsync(
                "http-5xx",
                $"{recentErrors} server errors in the last {window.TotalMinutes:0} minutes.",
                null,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
