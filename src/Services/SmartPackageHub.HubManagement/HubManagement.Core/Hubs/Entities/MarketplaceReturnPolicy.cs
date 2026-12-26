using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Platform-wide seller / marketplace return window policy (independent of delivery courier),
    /// optionally scoped to a product category (e.g. Flipkart + Apparel &amp; Accessories = 10 days,
    /// Flipkart + Medicines = 2 days). A null Category serves as that seller's default policy.
    /// </summary>
    public sealed class MarketplaceReturnPolicy : EntityBase, IAggregateRoot
    {
        public const int DefaultReturnWindowDays = 7;
        public const int MaxReturnWindowDays = 90;

        public string SellerName { get; private set; } = null!;
        public string? Category { get; private set; }
        public int ReturnWindowDays { get; private set; }
        public bool IsNonReturnable { get; private set; }
        public string? Notes { get; private set; }
        public bool IsActive { get; private set; } = true;
        public DateTime CreatedAtUtc { get; private set; }
        public DateTime UpdatedAtUtc { get; private set; }

        private MarketplaceReturnPolicy() { }

        private MarketplaceReturnPolicy(
            string sellerName,
            string? category,
            int returnWindowDays,
            bool isNonReturnable,
            string? notes,
            bool isActive,
            DateTime nowUtc)
        {
            SellerName = sellerName;
            Category = category;
            ReturnWindowDays = returnWindowDays;
            IsNonReturnable = isNonReturnable;
            Notes = notes;
            IsActive = isActive;
            CreatedAtUtc = nowUtc;
            UpdatedAtUtc = nowUtc;
        }

        public static MarketplaceReturnPolicy Create(
            string sellerName,
            string? category,
            int returnWindowDays,
            bool isNonReturnable = false,
            string? notes = null,
            bool isActive = true,
            DateTime? nowUtc = null)
        {
            var cleanedSeller = ValidateSellerName(sellerName);
            var cleanedCategory = CleanOptional(category, 100);
            var resolvedDays = ValidateReturnWindowDays(returnWindowDays, isNonReturnable);
            var cleanedNotes = CleanOptional(notes, 240);
            var utc = DateTime.SpecifyKind(nowUtc ?? DateTime.UtcNow, DateTimeKind.Utc);

            return new MarketplaceReturnPolicy(
                cleanedSeller,
                cleanedCategory,
                resolvedDays,
                isNonReturnable,
                cleanedNotes,
                isActive,
                utc);
        }

        public void Update(
            string sellerName,
            string? category,
            int returnWindowDays,
            bool isNonReturnable,
            string? notes,
            bool isActive,
            DateTime? nowUtc = null)
        {
            SellerName = ValidateSellerName(sellerName);
            Category = CleanOptional(category, 100);
            ReturnWindowDays = ValidateReturnWindowDays(returnWindowDays, isNonReturnable);
            IsNonReturnable = isNonReturnable;
            Notes = CleanOptional(notes, 240);
            IsActive = isActive;
            UpdatedAtUtc = DateTime.SpecifyKind(nowUtc ?? DateTime.UtcNow, DateTimeKind.Utc);
        }

        private static string ValidateSellerName(string sellerName)
        {
            if (string.IsNullOrWhiteSpace(sellerName))
                throw new ArgumentException("Seller / marketplace name is required.", nameof(sellerName));

            var trimmed = sellerName.Trim();
            if (trimmed.Length > 100)
                throw new ArgumentException("Seller / marketplace name must be 100 characters or fewer.", nameof(sellerName));

            return trimmed;
        }

        private static int ValidateReturnWindowDays(int returnWindowDays, bool isNonReturnable)
        {
            if (isNonReturnable)
            {
                if (returnWindowDays < 0 || returnWindowDays > MaxReturnWindowDays)
                    throw new ArgumentOutOfRangeException(nameof(returnWindowDays), "Return window must be 0–90 days.");
                return 0;
            }

            if (returnWindowDays < 1 || returnWindowDays > MaxReturnWindowDays)
                throw new ArgumentOutOfRangeException(nameof(returnWindowDays), "Return window must be 1–90 days.");

            return returnWindowDays;
        }

        private static string? CleanOptional(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }
    }
}
