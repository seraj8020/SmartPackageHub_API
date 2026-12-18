using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Messaging.Abstractions;
using SmartPackageHub.Common.Services.Messaging.Models;
using SmartPackageHub.Common.Services.Ops.Abstractions;

namespace SmartPackageHub.Common.Services.Ops.Services
{
    /// <summary>
    /// Critical log + optional email + optional webhook on background job failure.
    /// </summary>
    public sealed class OpsJobAlerter : IOpsJobAlerter
    {
        private static readonly Action<ILogger, string, string, Exception?> LogCritical =
            LoggerMessage.Define<string, string>(
                LogLevel.Critical,
                new EventId(1, nameof(OpsJobAlerter)),
                "OPS ALERT [{JobName}]: {Summary}");

        private static readonly Action<ILogger, string, Exception?> LogEmailFailed =
            LoggerMessage.Define<string>(
                LogLevel.Warning,
                new EventId(2, nameof(OpsJobAlerter)),
                "Ops alert email failed for job {JobName}");

        private static readonly Action<ILogger, string, Exception?> LogWebhookFailed =
            LoggerMessage.Define<string>(
                LogLevel.Warning,
                new EventId(3, nameof(OpsJobAlerter)),
                "Ops alert webhook failed for job {JobName}");

        private readonly IEmailSender _email;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IOptionsMonitor<OpsJobAlertOptions> _alertOptions;
        private readonly IOptionsMonitor<EmailOptions> _emailOptions;
        private readonly ILogger<OpsJobAlerter> _logger;

        public OpsJobAlerter(
            IEmailSender email,
            IHttpClientFactory httpClientFactory,
            IOptionsMonitor<OpsJobAlertOptions> alertOptions,
            IOptionsMonitor<EmailOptions> emailOptions,
            ILogger<OpsJobAlerter> logger)
        {
            _email = email;
            _httpClientFactory = httpClientFactory;
            _alertOptions = alertOptions;
            _emailOptions = emailOptions;
            _logger = logger;
        }

        public async Task NotifyFailureAsync(
            string jobName,
            string summary,
            Exception? exception,
            CancellationToken cancellationToken = default)
        {
            var detail = exception is null
                ? summary
                : $"{summary} | {exception.GetType().Name}: {exception.Message}";
            LogCritical(_logger, jobName, detail, exception);

            var opts = _alertOptions.CurrentValue;
            await TryEmailAsync(jobName, detail, opts, cancellationToken).ConfigureAwait(false);
            await TryWebhookAsync(jobName, detail, opts, cancellationToken).ConfigureAwait(false);
        }

        private async Task TryEmailAsync(
            string jobName,
            string detail,
            OpsJobAlertOptions opts,
            CancellationToken cancellationToken)
        {
            var to = opts.AlertEmail?.Trim();
            if (string.IsNullOrWhiteSpace(to) || !_emailOptions.CurrentValue.Enabled)
                return;

            try
            {
                await _email.SendAsync(
                        new EmailSendRequest(
                            to,
                            $"[SPH] Job failure: {jobName}",
                            detail,
                            IdempotencyKey: $"ops-alert:{jobName}:{DateTime.UtcNow:yyyyMMddHHmm}"),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogEmailFailed(_logger, jobName, ex);
            }
        }

        private async Task TryWebhookAsync(
            string jobName,
            string detail,
            OpsJobAlertOptions opts,
            CancellationToken cancellationToken)
        {
            var uri = opts.AlertWebhookUrl;
            if (uri is null ||
                !uri.IsAbsoluteUri ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            try
            {
                var client = _httpClientFactory.CreateClient(nameof(OpsJobAlerter));
                using var response = await client.PostAsJsonAsync(
                        uri,
                        new
                        {
                            job = jobName,
                            level = "critical",
                            message = detail,
                            atUtc = DateTime.UtcNow,
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogWebhookFailed(_logger, jobName, ex);
            }
        }
    }
}
