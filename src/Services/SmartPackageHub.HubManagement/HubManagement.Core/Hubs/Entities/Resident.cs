using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    public sealed class Resident : EntityBase, IAggregateRoot
    {
        
        public Guid SocietyId { get; private set; }
        public Guid UserId { get; private set; }
        public string? FullName { get; private set; }
        public string? PhoneNumber { get; private set; }
        public string? TowerWing { get; private set; }
        public UnitNumber? Unit { get; private set; } //flat number
        public bool IsMember { get; private set; }
#pragma warning disable CA1056 // Stored as text in the residents table, including relative paths.
        public string? AvatarUrl { get; private set; }
#pragma warning restore CA1056
        public bool IsActive { get; private set; }

        private readonly List<VacationHold> _vacationHolds = new();

        // Expose as read-only collection to encapsulate state modifications
        public IReadOnlyCollection<VacationHold> VacationHolds => _vacationHolds.AsReadOnly();

        private readonly List<Membership> _memberships = new();
        public IReadOnlyCollection<Membership> Memberships => _memberships.AsReadOnly();

        private Resident() { }

        private Resident(Guid societyId, Guid userId, string fullname, string phoneNo, string towerWing, string unitNumber, bool isMember, string? avatarUrl, bool isActive)
        {
            this.SocietyId = societyId;
            this.UserId = userId;
            this.FullName = fullname;
            this.PhoneNumber = phoneNo;
            this.TowerWing = towerWing;
            this.Unit = UnitNumber.Create(unitNumber);
            this.IsMember = isMember;
            this.AvatarUrl = avatarUrl;
            this.IsActive = isActive;
        }

#pragma warning disable CA1054 // The avatar value is persisted as text and may be a relative path.
        public static Resident Create(Guid societyId, Guid userId, string fullname, string phoneNo, string towerWing, string unitNumber, bool isMember, Uri? picUrl, bool isActive)
        {
            if (string.IsNullOrWhiteSpace(fullname))
                throw new ArgumentException("Name cannot be empty.", nameof(fullname));
            if (string.IsNullOrWhiteSpace(phoneNo))
                throw new ArgumentException("Mobile number cannot be empty.", nameof(phoneNo));
            if (string.IsNullOrWhiteSpace(towerWing))
                throw new ArgumentException("Tower or wing cannot be empty.", nameof(towerWing));
            if (string.IsNullOrWhiteSpace(unitNumber))
                throw new ArgumentException("Flat number cannot be empty.", nameof(unitNumber));
            var avatar = picUrl is null || string.IsNullOrWhiteSpace(picUrl.OriginalString)
                ? string.Empty
                : picUrl.ToString();
            return new Resident(societyId, userId, fullname.Trim(), phoneNo.Trim(), towerWing.Trim(), unitNumber, isMember, avatar, isActive);
        }

        public static Resident Create(Guid societyId, Guid userId, string fullname, string phoneNo, string towerWing, string unitNumber, bool isMember, string? avatarUrl, bool isActive)
        {
            Uri? uri = null;
            if (!string.IsNullOrWhiteSpace(avatarUrl) &&
                Uri.TryCreate(avatarUrl, UriKind.RelativeOrAbsolute, out var parsed))
            {
                uri = parsed;
            }

            return Create(societyId, userId, fullname, phoneNo, towerWing, unitNumber, isMember, uri, isActive);
        }
#pragma warning restore CA1054
        // Domain Logic: Business rule constraint implementation
        public void ScheduleVacationHold(Guid societyId, Guid holdId, DateTime fromDate, DateTime toDate, bool isActive)
        {
            // Rule: Avoid overlapping vacation holds
            bool hasOverlap = _vacationHolds.Any(h =>
                h.IsActive &&
                (fromDate.Date <= h.ToDate && toDate.Date >= h.FromDate));

            if (hasOverlap)
                throw new InvalidOperationException("Cannot schedule overlapping vacation holds.");

            var hold = VacationHold.Create(societyId, Id, fromDate, toDate, isActive);
            _vacationHolds.Add(hold);
        }

        public bool IsPackageDeliveryPaused(DateTime trackingDate)
        {
            return _vacationHolds.Any(h => h.CoversDate(trackingDate));
        }

        public void ChangeUnit(UnitNumber newUnit)
        {
            Unit = newUnit ?? throw new ArgumentNullException(nameof(newUnit));
        }

        public void UpdateAdminManagedDetails(string fullName, string phoneNumber, string towerWing, string unitNumber, bool isActive, Guid societyId)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                throw new ArgumentException("Name cannot be empty.", nameof(fullName));
            if (string.IsNullOrWhiteSpace(phoneNumber))
                throw new ArgumentException("Mobile number cannot be empty.", nameof(phoneNumber));
            if (string.IsNullOrWhiteSpace(towerWing))
                throw new ArgumentException("Tower or wing cannot be empty.", nameof(towerWing));
            if (string.IsNullOrWhiteSpace(unitNumber))
                throw new ArgumentException("Flat number cannot be empty.", nameof(unitNumber));
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));

            FullName = fullName.Trim();
            PhoneNumber = phoneNumber.Trim();
            TowerWing = towerWing.Trim();
            Unit = UnitNumber.Create(unitNumber);
            IsActive = isActive;
            SocietyId = societyId;
        }

        public void AddMembership(Membership membership)
        {
            ArgumentNullException.ThrowIfNull(membership);

            _memberships.Add(membership);
            IsMember = true;
        }

        public bool HasActiveSubscription(DateTime currentTime)
        {
            return _memberships.Any(m => string.Equals(m.Status, "Active", StringComparison.Ordinal) && m.IsMembershipValid(currentTime));
        }

        /// <summary>
        /// Soft erase: remove identifying PII, deactivate the resident, keep the row for referential integrity.
        /// Operational package PII is purged immediately after approval; audit residue keeps ids and timestamps.
        /// </summary>
        public void ApplySoftErasure(Guid erasureRequestId)
        {
            var token = erasureRequestId.ToString("N")[..8];
            FullName = $"Erased Resident {token}";
            PhoneNumber = $"000-{token}";
            TowerWing = "N/A";
            Unit = UnitNumber.Create("ERASED");
            AvatarUrl = null;
            IsActive = false;
            IsMember = false;
        }
    }
}
