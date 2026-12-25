using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Messaging.Abstractions;
using SmartPackageHub.Common.Services.Messaging.Guards;
using SmartPackageHub.Common.Services.Messaging.Models;

namespace SmartPackageHub.Common.Services.Messaging.Services
{
    /// <summary>
    /// HTTP client for Fast2SMS /dev/bulkV2.
    /// On DLT routes: fail closed when PE / header / template ID is missing; reject promotional copy.
    /// </summary>
    public sealed class Fast2SmsClient : ISmsSender
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly Action<ILogger, Exception?> LogDisabled =
            LoggerMessage.Define(
                LogLevel.Warning,
                new EventId(1, nameof(Fast2SmsClient)),
                "Fast2SMS disabled or ApiKey missing; treating as submitted for local/dev.");

        private static readonly Action<ILogger, string, Exception?> LogNonJson =
            LoggerMessage.Define<string>(
                LogLevel.Warning,
                new EventId(2, nameof(Fast2SmsClient)),
                "Fast2SMS returned non-JSON body: {Body}");

        private static readonly Action<ILogger, string, string?, Exception?> LogDltFailClosed =
            LoggerMessage.Define<string, string?>(
                LogLevel.Error,
                new EventId(3, nameof(Fast2SmsClient)),
                "TRAI/DLT fail-closed: SMS not sent. Reason={Reason}; TemplateKey={TemplateKey}");

        private static readonly Action<ILogger, string, Exception?> LogPromoRejected =
            LoggerMessage.Define<string>(
                LogLevel.Error,
                new EventId(4, nameof(Fast2SmsClient)),
                "TRAI/DLT fail-closed: promotional copy blocked for TemplateKey={TemplateKey}");

        private readonly HttpClient _http;
        private readonly Fast2SmsOptions _options;
        private readonly ILogger<Fast2SmsClient> _logger;

        public Fast2SmsClient(HttpClient http, IOptions<Fast2SmsOptions> options, ILogger<Fast2SmsClient> logger)
        {
            ArgumentNullException.ThrowIfNull(http);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(logger);
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<SmsSendResult> SendAsync(SmsSendRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (IsDevBypass())
            {
                LogDisabled(_logger, null);
                return new SmsSendResult(true, $"dev-{request.IdempotencyKey}", null);
            }

            var preflight = Preflight(request);
            if (preflight is not null)
                return preflight;

            if (!PhoneNumberGuard.TryNormalizeIndiaMobile(request.DestinationE164OrLocal, out var numbers))
                return new SmsSendResult(false, null, "Invalid India mobile number.");

            using var message = new HttpRequestMessage(HttpMethod.Post, "/dev/bulkV2");
            message.Headers.TryAddWithoutValidation("Authorization", _options.ApiKey);
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            message.Content = new FormUrlEncodedContent(BuildPayload(request, numbers));

            using var response = await _http.SendAsync(message, cancellationToken).ConfigureAwait(false);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseProviderResponse(response, raw);
        }

        private bool IsDevBypass() =>
            !_options.Enabled
            || string.IsNullOrWhiteSpace(_options.ApiKey)
            || _options.ApiKey.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);

        private SmsSendResult? Preflight(SmsSendRequest request)
        {
            if (TransactionalSmsTemplates.ContainsPromotionalCopy(request.MessageBody))
            {
                LogPromoRejected(_logger, request.TemplateKey ?? "(none)", null);
                return new SmsSendResult(
                    false,
                    null,
                    "Transactional SMS rejected: promotional / marketing copy is not allowed.");
            }

            if (!_options.IsDltRoute())
                return null;

            var gateError = ValidateDltConfig(request.TemplateKey);
            if (gateError is null)
                return null;

            LogDltFailClosed(_logger, gateError, request.TemplateKey, null);
            return new SmsSendResult(false, null, gateError);
        }

        private string? ValidateDltConfig(string? templateKey)
        {
            if (string.IsNullOrWhiteSpace(_options.PrincipalEntityId))
                return "DLT Principal Entity (PE) ID is not configured (Fast2Sms:PrincipalEntityId).";

            if (string.IsNullOrWhiteSpace(_options.SenderId))
                return "DLT sender header is not configured (Fast2Sms:SenderId).";

            if (string.IsNullOrWhiteSpace(templateKey))
                return "SMS template key is required for DLT sends (LoginOtp, PickupOtp, or ParcelReady).";

            var resolvedKey = TransactionalSmsTemplates.ResolveDltTemplateKey(templateKey);
            if (string.IsNullOrEmpty(resolvedKey))
                return $"SMS template '{templateKey}' is not a registered transactional DLT template key.";

            var messageId = _options.ResolveTemplateMessageId(resolvedKey);
            if (string.IsNullOrWhiteSpace(messageId))
            {
                return $"DLT template Message ID is not configured for '{resolvedKey}' " +
                       $"(Fast2Sms:DltTemplates:{resolvedKey}).";
            }

            return null;
        }

        private Dictionary<string, string> BuildPayload(SmsSendRequest request, string numbers)
        {
            var route = string.IsNullOrWhiteSpace(_options.Route) ? "q" : _options.Route.Trim();
            var map = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["route"] = route,
                ["numbers"] = numbers,
                ["flash"] = "0",
                ["sms_details"] = "1",
                ["udf1"] = request.IdempotencyKey
            };

            if (request.UserDefinedFields != null)
            {
                foreach (var pair in request.UserDefinedFields)
                    map[pair.Key] = pair.Value;
            }

            if (_options.IsDltRoute())
                ApplyDltFields(map, request);
            else
                map["message"] = request.MessageBody;

            return map;
        }

        private void ApplyDltFields(Dictionary<string, string> map, SmsSendRequest request)
        {
            var templateKey = TransactionalSmsTemplates.ResolveDltTemplateKey(request.TemplateKey);
            var messageId = _options.ResolveTemplateMessageId(templateKey) ?? _options.DltMessageId;

            map["sender_id"] = request.SenderId ?? _options.SenderId;
            map["message"] = messageId;
            if (!string.IsNullOrWhiteSpace(_options.PrincipalEntityId))
                map["entity_id"] = _options.PrincipalEntityId.Trim();

            var variables = request.DltVariableValues;
            if (string.IsNullOrWhiteSpace(variables))
                variables = TransactionalSmsTemplates.TryRecoverDltVariables(templateKey, request.MessageBody);
            if (string.IsNullOrWhiteSpace(variables))
                variables = request.MessageBody.Length <= 30 ? request.MessageBody : request.MessageBody[..30];

            map["variables_values"] = variables;
        }

        private SmsSendResult ParseProviderResponse(HttpResponseMessage response, string raw)
        {
            Fast2SmsApiResponse? parsed = null;
            try
            {
                parsed = JsonSerializer.Deserialize<Fast2SmsApiResponse>(raw, JsonOptions);
            }
            catch (JsonException ex)
            {
                LogNonJson(_logger, raw, ex);
            }

            if (!response.IsSuccessStatusCode || parsed is null || !parsed.Return)
            {
                var err = parsed?.Message is { Count: > 0 } msgs
                    ? string.Join("; ", msgs)
                    : $"HTTP {(int)response.StatusCode}: {raw}";
                return new SmsSendResult(false, parsed?.RequestId, err);
            }

            return new SmsSendResult(true, parsed.RequestId, null);
        }
    }
}
