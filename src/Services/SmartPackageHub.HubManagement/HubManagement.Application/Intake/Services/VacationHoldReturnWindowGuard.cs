using System.Globalization;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.Intake.Services
{
    /// <summary>
    /// Enforces the platform rule: do not accept a parcel when the resident's remaining
    /// vacation hold period (arrival date to ToDate) equals or exceeds the seller/marketplace
    /// (and optional category) return window. Non-returnable categories are accepted, and
    /// unconfigured sellers/categories fall back to 7 days.
    /// </summary>
    public static class VacationHoldReturnWindowGuard
    {
        public static VacationHoldIntakeEvaluation Evaluate(
            VacationHold? coveringHold,
            DateTime arrivalUtc,
            string? sellerName,
            string? category,
            IReadOnlyList<MarketplaceReturnPolicy> policies)
        {
            if (coveringHold is null || !coveringHold.IsActive)
            {
                return new VacationHoldIntakeEvaluation(
                    Blocked: false,
                    Reason: null,
                    RemainingHoldDays: 0,
                    EffectiveReturnWindowDays: MarketplaceReturnPolicy.DefaultReturnWindowDays,
                    IsNonReturnable: false,
                    MatchedPolicyLabel: null);
            }

            var remainingDays = CalculateRemainingDays(coveringHold, arrivalUtc);
            var matched = ResolvePolicy(policies, sellerName, category);

            if (matched is not null && matched.IsNonReturnable)
            {
                return new VacationHoldIntakeEvaluation(
                    Blocked: false,
                    Reason: null,
                    RemainingHoldDays: remainingDays,
                    EffectiveReturnWindowDays: 0,
                    IsNonReturnable: true,
                    MatchedPolicyLabel: FormatPolicyLabel(matched));
            }

            var returnWindowDays = matched?.ReturnWindowDays ?? MarketplaceReturnPolicy.DefaultReturnWindowDays;
            var policyLabel = matched is not null ? FormatPolicyLabel(matched) : null;

            if (remainingDays >= returnWindowDays)
            {
                var dayWord = remainingDays == 1 ? "day" : "days";
                var untilLabel = coveringHold.ToDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
                var windowTarget = policyLabel is not null
                    ? $"{policyLabel}'s {returnWindowDays}-day return window"
                    : $"the default {returnWindowDays}-day return window";
                var reason =
                    $"Parcel cannot be accepted: resident's vacation hold has {remainingDays} {dayWord} remaining (until {untilLabel}), which meets or exceeds {windowTarget}.";

                return new VacationHoldIntakeEvaluation(
                    Blocked: true,
                    Reason: reason,
                    RemainingHoldDays: remainingDays,
                    EffectiveReturnWindowDays: returnWindowDays,
                    IsNonReturnable: false,
                    MatchedPolicyLabel: policyLabel);
            }

            return new VacationHoldIntakeEvaluation(
                Blocked: false,
                Reason: null,
                RemainingHoldDays: remainingDays,
                EffectiveReturnWindowDays: returnWindowDays,
                IsNonReturnable: false,
                MatchedPolicyLabel: policyLabel);
        }

        public static int CalculateRemainingDays(VacationHold hold, DateTime arrivalUtc)
        {
            ArgumentNullException.ThrowIfNull(hold);
            return Math.Max(0, (hold.ToDate.Date - arrivalUtc.Date).Days);
        }

        public static MarketplaceReturnPolicy? ResolvePolicy(
            IReadOnlyList<MarketplaceReturnPolicy>? policies,
            string? sellerName,
            string? category)
        {
            if (policies is null || policies.Count == 0 || string.IsNullOrWhiteSpace(sellerName))
                return null;

            var active = policies.Where(policy => policy.IsActive && SellerMatches(policy.SellerName, sellerName)).ToList();
            if (active.Count == 0)
                return null;

            var cleanedCategory = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
            if (cleanedCategory is not null &&
                !string.Equals(cleanedCategory, "Miscellaneous", StringComparison.OrdinalIgnoreCase))
            {
                var exact = active.FirstOrDefault(policy =>
                    !string.IsNullOrWhiteSpace(policy.Category) &&
                    string.Equals(policy.Category.Trim(), cleanedCategory, StringComparison.OrdinalIgnoreCase));
                if (exact is not null)
                    return exact;
            }

            return active.FirstOrDefault(policy => string.IsNullOrWhiteSpace(policy.Category));
        }

        private static bool SellerMatches(string policySeller, string inputSeller)
        {
            var left = NormalizeSeller(policySeller);
            var right = NormalizeSeller(inputSeller);
            return left.Length > 0 && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeSeller(string value)
        {
            var trimmed = value.Trim();
            if (trimmed.EndsWith(".in", StringComparison.OrdinalIgnoreCase))
                return trimmed[..^3].Trim();
            if (trimmed.EndsWith(".com", StringComparison.OrdinalIgnoreCase))
                return trimmed[..^4].Trim();
            return trimmed;
        }

        private static string FormatPolicyLabel(MarketplaceReturnPolicy policy) =>
            string.IsNullOrWhiteSpace(policy.Category)
                ? policy.SellerName
                : $"{policy.SellerName} ({policy.Category})";
    }
}
