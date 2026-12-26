using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Entities;
using System.ComponentModel.DataAnnotations;

namespace HubManagement.Core.Hubs.Entities
{
    public sealed class Package : EntityBase, IAggregateRoot
    {
        [Required]
        public string PkgNumber { get; private set; } = null!;

        [Required]
        public TrackingNumber SphTrackingNumber { get; private set; } = null!;
        public Guid SocietyId { get; private set; }
        public Guid? ResidentId { get; private set; }
        public Guid? ShelfId { get; private set; }
        public DateTime? ShelfAssignedAtUtc { get; private set; }
        public DateTime? OverdueReminderDismissedAtUtc { get; private set; }
        public Guid? SecureBagId { get; private set; }
        public Guid? DigitalSignOffReceiptId { get; private set; }
        public Guid StaffUserId { get; private set; }
        public Guid? VacationHoldId { get; private set; }
        /// <summary>Resident preference: DoorDelivery or CounterPickup (staff may override at handover).</summary>
        public string? PreferredDeliveryMethod { get; private set; }
        public PackageDimensions Dimensions { get; private set; } = null!;
        public string? Category { get; private set; }
        public string? SellerName { get; private set; }
        [Required]
        public string CourierAwb { get; private set; } = null!;
        public string? CourierPartner { get; private set; }
        public string RecipientName { get; private set; } = null!;
        public string TowerWing { get; private set; } = null!;
        public UnitNumber FlatNumber { get; private set; } = null!;
        public PackageStatus Status { get; private set; }
        public bool IsColdStorage { get; private set; }
        public bool IsCod { get; private set; }
        public decimal? CodAmount { get; private set; }
        public CodApprovalStatus CodApprovalStatus { get; private set; }
        public PackageIntake PackageIntake { get; private set; } = null!;
        public DateTime RecievedAt { get; private set; }

        /// <summary>Set when delivered-package retention anonymise/hard-delete has been applied.</summary>
        public DateTime? RetentionPurgedAtUtc { get; private set; }

        private readonly List<PackageImage> _images = new();
        public IReadOnlyCollection<PackageImage> Images => _images.AsReadOnly();

        private Package() { }
        private Package(
            Guid societyId,
            Guid? residentId,
            Guid? shelfId,
            Guid staffUserId,
            Guid? vacationHoldId,
            string pkgNumber,
            string trackingNumber,
            PackageDimensions dimensions,
            string courierPartnerName,
            string courierAwb,
            string recipientName,
            //string? contactPhone,
            string towerWing,
            string flatNumber,
            PackageStatus status,
            bool isColdStorage,
            //bool isDamaged,
            bool isCod,
            decimal? codAmount,
            CodApprovalStatus codApprovalStatus,
            DateTime receivedAt,
            Guid? secureBagId = null,
            Guid? digitalSignOffReceiptId = null,
            string? category = null,
            string? sellerName = null)
        {
            this.SocietyId = societyId;
            this.ResidentId = residentId;
            this.ShelfId = shelfId;
            this.SecureBagId = secureBagId;
            this.DigitalSignOffReceiptId = digitalSignOffReceiptId;
            this.StaffUserId = staffUserId;
            this.VacationHoldId = vacationHoldId;
            this.PkgNumber = pkgNumber;
            this.SphTrackingNumber = TrackingNumber.Create(trackingNumber);
            this.Dimensions = dimensions;
            this.CourierPartner = courierPartnerName;
            this.CourierAwb = courierAwb;
            this.Category = category;
            this.SellerName = sellerName;
            this.RecipientName = recipientName;
            this.TowerWing = towerWing;
            this.FlatNumber = UnitNumber.Create(flatNumber);
            this.Status = status;
            this.IsColdStorage = isColdStorage;
            this.IsCod = isCod;
            this.CodAmount = codAmount;
            this.CodApprovalStatus = codApprovalStatus;
            this.RecievedAt = receivedAt;

            // Generate the intake child entity implicitly upon creation
            PackageIntake = PackageIntake.Create(Id, staffUserId, DateTime.UtcNow, "missing", string.Empty, 5, string.Empty);
        }

        public static Package Create(
            Guid societyId,
            Guid? residentId,
            Guid? shelfId,
            Guid staffUserId,
            string trackingNumber,
            PackageDimensions dimensions,
            string courierPartnerName,
            string courierAwb,
            string recipientName,
            string towerWing,
            string flatNumber,
            PackageStatus status,
            DateTime receivedAt,
            //string? contactPhone = null,
            bool isColdStorage = false,
            //bool isDamaged = false,
            bool isCod = false,
            decimal? codAmount = null,
            Guid? vacationHoldId = null,
            string? pkgNumber = null,
            Guid? secureBagId = null,
            Guid? digitalSignOffReceiptId = null,
            string? category = null,
            string? sellerName = null)
        {
            var resolvedPkgNumber = string.IsNullOrWhiteSpace(pkgNumber) ? trackingNumber : pkgNumber;
            var codApproval = isCod ? CodApprovalStatus.Pending : CodApprovalStatus.None;
            var package = new Package(
                societyId,
                residentId,
                shelfId,
                staffUserId,
                vacationHoldId,
                resolvedPkgNumber,
                trackingNumber,
                dimensions,
                courierPartnerName,
                courierAwb,
                recipientName,
               // contactPhone,
                towerWing,
                flatNumber,
                status,
                isColdStorage,
               // isDamaged,
                isCod,
                isCod ? codAmount : null,
                codApproval,
                receivedAt,
                secureBagId,
                digitalSignOffReceiptId,
                category,
                sellerName);
            return package;
        }

        public void AssignShelf(Guid shelfId)
        {
            ShelfId = shelfId;
            ShelfAssignedAtUtc = DateTime.UtcNow;
        }

        public void DismissOverdueReminder(DateTime dismissedAtUtc)
        {
            OverdueReminderDismissedAtUtc = DateTime.SpecifyKind(dismissedAtUtc, DateTimeKind.Utc);
        }

        public void AssignSecureBag(Guid secureBagId)
        {
            SecureBagId = secureBagId;
        }

        public void LinkDigitalSignOffReceipt(Guid receiptId)
        {
            DigitalSignOffReceiptId = receiptId;
        }

        public void LinkResident(Guid residentId)
        {
            ResidentId = residentId;
        }

        public void ApplyVacationHold(Guid holdId)
        {
            VacationHoldId = holdId;
        }

        public void SetPreferredDeliveryMethod(string method)
        {
            var normalized = (method ?? string.Empty).Trim();
            if (!string.Equals(normalized, "DoorDelivery", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(normalized, "CounterPickup", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Delivery method must be DoorDelivery or CounterPickup.",
                    nameof(method));
            }

            PreferredDeliveryMethod = string.Equals(normalized, "DoorDelivery", StringComparison.OrdinalIgnoreCase)
                ? "DoorDelivery"
                : "CounterPickup";
        }

        // Domain Behavior: Adding an image to the tracking package
        public void AttachEvidenceImage(string kind = "Evidence")
        {
            var image = PackageImage.Create(Id, PackageIntake.Id, kind, string.Empty, string.Empty, DateTime.UtcNow);
            _images.Add(image);
        }

        // Domain Behavior: Managing state transitions strictly through business rules
        public void ShelfPackage()
        {
            if (Status != PackageStatus.Received)
                throw new InvalidOperationException("Only received packages can be shelved.");

            if (IsCod && CodApprovalStatus != CodApprovalStatus.Approved)
                throw new InvalidOperationException("COD packages require resident approval before shelving.");

            Status = PackageStatus.Shelved;
        }

        public void ApproveCod()
        {
            if (!IsCod)
                throw new InvalidOperationException("Only COD packages can be approved.");
            if (CodApprovalStatus != CodApprovalStatus.Pending)
                throw new InvalidOperationException("COD approval is not pending for this package.");

            CodApprovalStatus = CodApprovalStatus.Approved;
        }

        public void RejectCod()
        {
            if (!IsCod)
                throw new InvalidOperationException("Only COD packages can be rejected.");
            if (CodApprovalStatus != CodApprovalStatus.Pending)
                throw new InvalidOperationException("COD approval is not pending for this package.");

            CodApprovalStatus = CodApprovalStatus.Rejected;
        }

        public void DispatchPackage()
        {
            if (Status != PackageStatus.Shelved)
                throw new InvalidOperationException("Packages must be shelved before being dispatched.");

            Status = PackageStatus.Dispatched;
        }

        public void DeliverPackage()
        {
            if (Status != PackageStatus.Dispatched)
                throw new InvalidOperationException("Packages must be dispatched before they can be marked delivered.");

            Status = PackageStatus.Delivered;
        }

        public void MarkCollected()
        {
            if (Status == PackageStatus.Delivered)
                return;

            Status = PackageStatus.Delivered;
        }

        /// <summary>
        /// After a failed door delivery, restore the package to Shelved.
        /// Caller may AssignShelf first when moving to a different rack/tier.
        /// </summary>
        public void ReShelveAfterFailedDelivery()
        {
            if (Status != PackageStatus.Dispatched)
                throw new InvalidOperationException("Only dispatched packages can be re-shelved after a failed delivery.");
            if (ShelfId is null)
                throw new InvalidOperationException("Cannot re-shelve without an assigned shelf slot.");

            Status = PackageStatus.Shelved;
        }

        public void BeginReturn()
        {
            if (Status != PackageStatus.Delivered)
                throw new InvalidOperationException("Only delivered packages can enter a return flow.");

            Status = PackageStatus.ReturnRequested;
        }

        public void SyncReturnStatus(PackageReturnStatus returnStatus)
        {
            Status = returnStatus switch
            {
                PackageReturnStatus.ReturnRequested => PackageStatus.ReturnRequested,
                PackageReturnStatus.ReturnReceived => PackageStatus.ReturnReceived,
                PackageReturnStatus.ReturnShelved => PackageStatus.ReturnShelved,
                PackageReturnStatus.ReturnPickedByCourier => PackageStatus.ReturnPickedByCourier,
                PackageReturnStatus.ReturnClosed => PackageStatus.ReturnClosed,
                _ => throw new ArgumentOutOfRangeException(nameof(returnStatus), returnStatus, null),
            };
        }

        /// <summary>
        /// Scrubs resident-identifying fields after retention expiry. Keeps status/dates/ids for aggregates.
        /// </summary>
        public bool IsTerminalForErasure =>
            Status is PackageStatus.Delivered or PackageStatus.ReturnClosed
            || RetentionPurgedAtUtc.HasValue;

        /// <summary>Hides the resident name on an in-flight parcel; tower/flat/AWB stay until handover.</summary>
        public void RedactRecipientNameForErasure()
        {
            RecipientName = "REDACTED";
        }

        public void AnonymiseForRetention(DateTime purgedAtUtc)
        {
            if (RetentionPurgedAtUtc.HasValue)
                return;

            RecipientName = "REDACTED";
            TowerWing = "REDACTED";
            FlatNumber = UnitNumber.Create("REDACTED");
            ResidentId = null;
            CourierAwb = "REDACTED";
            PreferredDeliveryMethod = null;
            VacationHoldId = null;
            ShelfId = null;
            ShelfAssignedAtUtc = null;
            SecureBagId = null;
            RetentionPurgedAtUtc = DateTime.SpecifyKind(purgedAtUtc, DateTimeKind.Utc);
        }

        public void MarkRetentionPurged(DateTime purgedAtUtc)
        {
            RetentionPurgedAtUtc = DateTime.SpecifyKind(purgedAtUtc, DateTimeKind.Utc);
        }
    }
}
