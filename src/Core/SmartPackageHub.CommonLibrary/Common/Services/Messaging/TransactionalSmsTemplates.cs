using System.Globalization;
using System.Text.RegularExpressions;
using SmartPackageHub.Common.Services.Messaging.Encoding;

namespace SmartPackageHub.Common.Services.Messaging
{
    /// <summary>
    /// Canonical TRAI/DLT transactional SMS copy. Bodies must match registered templates;
    /// never append offers, discounts, or marketing CTAs.
    /// </summary>
    public static partial class TransactionalSmsTemplates
    {
        public const string LoginOtpKey = "LoginOtp";
        public const string PickupOtpKey = "PickupOtp";
        public const string ParcelReadyKey = "ParcelReady";

        private static readonly HashSet<string> ParcelReadyAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ParcelReadyKey,
            "IntakeReceived",
            "CodApprovalRequired",
            "ReturnRequested",
            "StaffReturnPickupRequested",
            "ServiceAlert"
        };

        public static TransactionalSmsCopy LoginOtp(string otp, int ttlMinutes)
        {
            var ttl = Math.Clamp(ttlMinutes, 1, 1440).ToString(CultureInfo.InvariantCulture);
            var body = SmsEncodingHelper.ToGsm7SafeOtpMessage(
                $"Smart Package Hub login OTP {otp}. Valid {ttl} min. Do not share.");
            return new TransactionalSmsCopy(LoginOtpKey, body, $"{otp}|{ttl}");
        }

        public static TransactionalSmsCopy PickupOtp(string otp, string awb, string validityLabel)
        {
            var safeAwb = SanitizeToken(awb, "AWB");
            var safeValidity = SanitizeToken(validityLabel, "limited time");
            var body = SmsEncodingHelper.ToGsm7SafeOtpMessage(
                $"Smart Package Hub OTP {otp} for AWB {safeAwb}. Valid {safeValidity}. Do not share.");
            return new TransactionalSmsCopy(PickupOtpKey, body, $"{otp}|{safeAwb}|{safeValidity}");
        }

        /// <summary>
        /// Parcel ready at hub. Shares the ParcelReady / service-alert DLT template with <see cref="ServiceAlert"/>.
        /// </summary>
        public static TransactionalSmsCopy ParcelReady(
            string courier,
            string awb,
            string flat,
            string shelf,
            string pickupOtp)
        {
            var c = SanitizeToken(courier, "Courier");
            var a = SanitizeToken(awb, "AWB");
            var f = SanitizeToken(flat, "Flat");
            var s = SanitizeToken(shelf, "unassigned");
            var o = SanitizeToken(pickupOtp, "pending");
            var summary = $"Package ready. Courier {c}. Flat {f}. Collect from {s}. OTP {o}";
            return ServiceAlert(summary, a);
        }

        /// <summary>
        /// Transactional service alert (parcel ready, COD approval, return requested).
        /// Registered DLT text: Smart Package Hub alert: {#var#}. Ref: {#var#}. Open the app for details.
        /// </summary>
        public static TransactionalSmsCopy ServiceAlert(string summary, string reference)
        {
            var s = SanitizeToken(summary, "Service update");
            var r = SanitizeToken(reference, "n/a");
            if (s.Length > 100)
                s = s[..97] + "...";
            var body = SmsEncodingHelper.ToGsm7SafeOtpMessage(
                $"Smart Package Hub alert: {s}. Ref: {r}. Open the app for details.");
            return new TransactionalSmsCopy(ParcelReadyKey, body, $"{s}|{r}");
        }

        public static string ResolveDltTemplateKey(string? notificationTemplateName)
        {
            if (string.IsNullOrWhiteSpace(notificationTemplateName))
                return string.Empty;

            if (string.Equals(notificationTemplateName, LoginOtpKey, StringComparison.OrdinalIgnoreCase))
                return LoginOtpKey;
            if (string.Equals(notificationTemplateName, PickupOtpKey, StringComparison.OrdinalIgnoreCase))
                return PickupOtpKey;
            if (ParcelReadyAliases.Contains(notificationTemplateName.Trim()))
                return ParcelReadyKey;

            return string.Empty;
        }

        /// <summary>
        /// Best-effort recovery of pipe-separated DLT variables from a previously built body
        /// (outbound worker path stores body only).
        /// </summary>
        public static string? TryRecoverDltVariables(string? templateKeyOrName, string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;

            var key = ResolveDltTemplateKey(templateKeyOrName);
            if (string.IsNullOrEmpty(key))
                key = templateKeyOrName?.Trim() ?? string.Empty;

            if (string.Equals(key, LoginOtpKey, StringComparison.OrdinalIgnoreCase))
            {
                var m = LoginOtpBodyRegex().Match(body);
                return m.Success ? $"{m.Groups["otp"].Value}|{m.Groups["ttl"].Value}" : ExtractFirstOtp(body);
            }

            if (string.Equals(key, PickupOtpKey, StringComparison.OrdinalIgnoreCase))
            {
                var m = PickupOtpBodyRegex().Match(body);
                return m.Success
                    ? $"{m.Groups["otp"].Value}|{m.Groups["awb"].Value}|{m.Groups["validity"].Value}"
                    : ExtractFirstOtp(body);
            }

            if (string.Equals(key, ParcelReadyKey, StringComparison.OrdinalIgnoreCase)
                && TryParseServiceAlertVariables(body, out var summary, out var reference))
            {
                return $"{summary}|{reference}";
            }

            return ExtractFirstOtp(body);
        }

        /// <summary>Reject promotional / marketing copy in transactional SMS.</summary>
        public static bool ContainsPromotionalCopy(string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return false;

            return PromoCopyRegex().IsMatch(body);
        }

        private static string SanitizeToken(string? value, string fallback)
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                return fallback;
            return trimmed.Replace("|", "/", StringComparison.Ordinal);
        }

        private static bool TryParseServiceAlertVariables(string body, out string summary, out string reference)
        {
            summary = string.Empty;
            reference = string.Empty;
            const string prefix = "Smart Package Hub alert: ";
            const string mid = ". Ref: ";
            const string suffix = ". Open the app";
            var start = body.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
                return false;
            start += prefix.Length;
            var midIdx = body.IndexOf(mid, start, StringComparison.OrdinalIgnoreCase);
            if (midIdx < 0)
                return false;
            var refStart = midIdx + mid.Length;
            var endIdx = body.IndexOf(suffix, refStart, StringComparison.OrdinalIgnoreCase);
            if (endIdx < 0)
                return false;
            summary = body[start..midIdx].Trim();
            reference = body[refStart..endIdx].Trim();
            return summary.Length > 0 && reference.Length > 0;
        }

        private static string? ExtractFirstOtp(string body)
        {
            for (var i = 0; i <= body.Length - 6; i++)
            {
                var allDigits = true;
                for (var j = 0; j < 6; j++)
                {
                    if (!char.IsDigit(body[i + j]))
                    {
                        allDigits = false;
                        break;
                    }
                }

                if (allDigits)
                    return body.Substring(i, 6);
            }

            return null;
        }

        [GeneratedRegex(
            @"Smart Package Hub login OTP (?<otp>\d{4,8})\. Valid (?<ttl>\d+) min",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
        private static partial Regex LoginOtpBodyRegex();

        [GeneratedRegex(
            @"Smart Package Hub OTP (?<otp>\d{4,8}) for AWB (?<awb>[^.]+)\. Valid (?<validity>[^.]+)\. Do not share",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
        private static partial Regex PickupOtpBodyRegex();

        [GeneratedRegex(
            @"\b(offer|offers|discount|promo|promotional|sale|unsubscribe|click here|buy now|limited[- ]time deal|% off)\b",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
        private static partial Regex PromoCopyRegex();
    }
}
