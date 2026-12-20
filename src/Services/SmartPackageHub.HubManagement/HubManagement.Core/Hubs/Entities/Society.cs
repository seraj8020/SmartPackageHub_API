using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Entities;
using SmartPackageHub.Domains.Abstractions.Models;
using System.ComponentModel.DataAnnotations;

namespace HubManagement.Core.Hubs.Entities
{
    public sealed class Society : EntityBase, IAggregateRoot
    {
        [Required]
        public string Name { get; private set; } = null!;

        public Address Address { get; private set; } = null!;

        public string? ContactEmail { get; private set; }

        public string? Phone { get; private set; }
        public DateTime? OnboardedAtUtc { get; private set; }

        /// <summary>When set, the society is offboarded: cool-off started or wipe completed.</summary>
        public DateTime? OffboardedAtUtc { get; private set; }

        /// <summary>DPA cool-off length in days (30–90; default 60).</summary>
        public int OffboardCoolOffDays { get; private set; } = 60;

        public Guid? ExportPackId { get; private set; }
        public DateTime? ExportGeneratedAtUtc { get; private set; }
        public DateTime? CoolOffStartedAtUtc { get; private set; }
        public DateTime? CoolOffEndsAtUtc { get; private set; }
        public Guid? CoolOffStartedByUserId { get; private set; }
        public DateTime? WipedAtUtc { get; private set; }
        public Guid? WipedByUserId { get; private set; }

        /// <summary>Hours after shelf assignment before a waiting package is overdue (default 24).</summary>
        public int OverdueAfterHours { get; private set; } = 24;

        /// <summary>Local time of day for daily collection reminders (society timezone).</summary>
        public TimeOnly CollectionReminderLocalTime { get; private set; } = new(10, 0);

        /// <summary>IANA or Windows timezone id for reminder scheduling (e.g. Asia/Kolkata).</summary>
        public string TimeZoneId { get; private set; } = "Asia/Kolkata";

        /// <summary>How long delivered package metadata is kept (12–24 months; default 24).</summary>
        public int DeliveredPackageRetentionMonths { get; private set; } = 24;

        /// <summary>Anonymise or HardDelete after retention (default Anonymise).</summary>
        public string DeliveredPackagePostRetentionAction { get; private set; } = "Anonymise";

        private Society() { }
        private Society(string name, Address address, string contactEmail, string phone)
        {
            //only mandatory fields are required in constructor
            this.Name = name;
            this.Address = address;
            this.ContactEmail = contactEmail;
            this.Phone = phone;
            OverdueAfterHours = 24;
            CollectionReminderLocalTime = new TimeOnly(10, 0);
            TimeZoneId = "Asia/Kolkata";
            DeliveredPackageRetentionMonths = 24;
            DeliveredPackagePostRetentionAction = "Anonymise";
            OffboardCoolOffDays = 60;
            MarkOnboarded(DateTime.UtcNow);
        }
        //Factory method to restore state

        public static Society Create(string name, Address address, string contactEmail, string phone)
        {
            return new Society(name, address, contactEmail, phone);
        }

        /// <summary>
        /// Ensures an onboard timestamp is present (create path + backfill for legacy null rows).
        /// </summary>
        public void MarkOnboarded(DateTime? atUtc = null)
        {
            if (OnboardedAtUtc.HasValue)
                return;

            var value = atUtc ?? DateTime.UtcNow;
            OnboardedAtUtc = value.Kind == DateTimeKind.Utc
                ? value
                : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
        }

        public bool IsLive => !OffboardedAtUtc.HasValue && !WipedAtUtc.HasValue;

        /// <summary>Resident, staff, and society-admin access is blocked during cool-off and after wipe.</summary>
        public bool IsAccessBlocked => !IsLive;

        public string OffboardPhase
        {
            get
            {
                if (WipedAtUtc.HasValue)
                    return "Wiped";
                if (CoolOffStartedAtUtc.HasValue)
                    return "CoolOff";
                if (ExportGeneratedAtUtc.HasValue)
                    return "Exported";
                return "Live";
            }
        }

        public void MarkOffboarded(DateTime? atUtc = null)
        {
            if (OffboardedAtUtc.HasValue)
                return;

            OffboardedAtUtc = ToUtc(atUtc ?? DateTime.UtcNow);
        }

        public void ConfigureOffboardCoolOffDays(int days)
        {
            if (days < 30 || days > 90)
                throw new ArgumentOutOfRangeException(nameof(days), "Cool-off must be 30–90 days.");
            if (CoolOffStartedAtUtc.HasValue)
                throw new InvalidOperationException("Cool-off length cannot change after cool-off has started.");

            OffboardCoolOffDays = days;
        }

        public void RecordExport(Guid exportPackId, DateTime atUtc)
        {
            if (WipedAtUtc.HasValue)
                throw new InvalidOperationException("This society has already been wiped.");
            if (exportPackId == Guid.Empty)
                throw new ArgumentException("Export pack id is required.", nameof(exportPackId));

            ExportPackId = exportPackId;
            ExportGeneratedAtUtc = ToUtc(atUtc);
        }

        public void StartCoolOff(Guid actorUserId, int? coolOffDays, DateTime atUtc)
        {
            if (WipedAtUtc.HasValue)
                throw new InvalidOperationException("This society has already been wiped.");
            if (CoolOffStartedAtUtc.HasValue)
                throw new InvalidOperationException("Cool-off has already started.");
            if (!ExportGeneratedAtUtc.HasValue || !ExportPackId.HasValue)
                throw new InvalidOperationException("Generate an export pack before starting cool-off.");
            if (actorUserId == Guid.Empty)
                throw new ArgumentException("Actor is required.", nameof(actorUserId));

            if (coolOffDays.HasValue)
                ConfigureOffboardCoolOffDays(coolOffDays.Value);

            var started = ToUtc(atUtc);
            CoolOffStartedAtUtc = started;
            CoolOffEndsAtUtc = started.AddDays(OffboardCoolOffDays);
            CoolOffStartedByUserId = actorUserId;
            MarkOffboarded(started);
        }

        public void MarkWiped(Guid actorUserId, DateTime atUtc)
        {
            if (WipedAtUtc.HasValue)
                throw new InvalidOperationException("This society has already been wiped.");
            if (!CoolOffStartedAtUtc.HasValue || !CoolOffEndsAtUtc.HasValue)
                throw new InvalidOperationException("Start cool-off before wiping society data.");
            if (ToUtc(atUtc) < CoolOffEndsAtUtc.Value)
                throw new InvalidOperationException("Cool-off has not ended yet.");
            if (actorUserId == Guid.Empty)
                throw new ArgumentException("Actor is required.", nameof(actorUserId));

            WipedAtUtc = ToUtc(atUtc);
            WipedByUserId = actorUserId;
            MarkOffboarded(WipedAtUtc);
        }

        public void AnonymiseAfterWipe()
        {
            var token = Id.ToString("N")[..8];
            Name = $"Offboarded society {token}";
            ContactEmail = null;
            Phone = null;
            Address = Address.Create(new AddressData
            {
                street = "REDACTED",
                city = "REDACTED",
                state = "REDACTED",
                zipCode = "000000",
                country = "REDACTED",
            });
        }

        private static DateTime ToUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc
                ? value
                : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);

        public void Rename(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name is required.", nameof(name));

            Name = name.Trim();
        }

        public void ChangeAddress(Address address)
        {
            Address = address ?? throw new ArgumentNullException(nameof(address));
        }

        public void ChangeContact(string? contactEmail, string? phone)
        {
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        }

        /// <summary>Hub overdue + daily collection reminder policies (society-scoped).</summary>
        public void ConfigureOverdueAndReminderPolicies(
            int overdueAfterHours,
            TimeOnly collectionReminderLocalTime,
            string timeZoneId)
        {
            if (overdueAfterHours < 1 || overdueAfterHours > 720)
                throw new ArgumentOutOfRangeException(nameof(overdueAfterHours), "Overdue threshold must be 1–720 hours.");
            if (string.IsNullOrWhiteSpace(timeZoneId))
                throw new ArgumentException("Time zone id is required.", nameof(timeZoneId));

            OverdueAfterHours = overdueAfterHours;
            CollectionReminderLocalTime = collectionReminderLocalTime;
            TimeZoneId = timeZoneId.Trim();
        }

        /// <summary>Delivered-package retention window and post-retention action (society/DPA override).</summary>
        public void ConfigureDeliveredPackageRetention(int retentionMonths, string postRetentionAction)
        {
            if (retentionMonths < 12 || retentionMonths > 24)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(retentionMonths),
                    "Delivered package retention must be 12–24 months.");
            }

            var action = (postRetentionAction ?? string.Empty).Trim();
            if (!string.Equals(action, "Anonymise", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(action, "HardDelete", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Post-retention action must be Anonymise or HardDelete.",
                    nameof(postRetentionAction));
            }

            DeliveredPackageRetentionMonths = retentionMonths;
            DeliveredPackagePostRetentionAction = string.Equals(
                    action,
                    "HardDelete",
                    StringComparison.OrdinalIgnoreCase)
                ? "HardDelete"
                : "Anonymise";
        }
    }
}

