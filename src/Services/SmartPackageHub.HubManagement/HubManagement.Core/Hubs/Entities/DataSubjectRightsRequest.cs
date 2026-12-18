using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Resident data-rights request (Correction | Erasure) — ENG-DPDP-04 / T4.
    /// Status clock: Open → InProgress → Done | Rejected. SLA pauses while awaiting society erase approval.
    /// Legacy Access / WithdrawConsent rows may still exist in the database but are no longer creatable.
    /// </summary>
    public sealed class DataSubjectRightsRequest : EntityBase, IAggregateRoot
    {
        public const string TypeAccess = "Access";
        public const string TypeCorrection = "Correction";
        public const string TypeErasure = "Erasure";
        public const string TypeWithdrawConsent = "WithdrawConsent";

        public const string StatusOpen = "Open";
        public const string StatusInProgress = "InProgress";
        public const string StatusDone = "Done";
        public const string StatusRejected = "Rejected";

        public Guid ResidentId { get; private set; }
        public Guid SocietyId { get; private set; }
        public string RequestType { get; private set; } = string.Empty;
        public string Status { get; private set; } = StatusOpen;
        public string? Detail { get; private set; }
        /// <summary>JSON payload for correction fields (name/phone/tower/flat).</summary>
        public string? RequestPayloadJson { get; private set; }
        public DateTime RequestedAtUtc { get; private set; }
        public DateTime? StartedAtUtc { get; private set; }
        public DateTime? CompletedAtUtc { get; private set; }
        public DateTime SlaDueAtUtc { get; private set; }
        public DateTime? SlaPausedAtUtc { get; private set; }
        public DateTime? SlaResumedAtUtc { get; private set; }
        public int SlaPausedTotalMinutes { get; private set; }
        public Guid? DecidedByUserId { get; private set; }
        public DateTime? DecidedAtUtc { get; private set; }
        public string? DecisionNote { get; private set; }
        public string? AdminNotes { get; private set; }
        public Guid? LinkedErasureRequestId { get; private set; }
        public string? AccessExportJson { get; private set; }
        public DateTime? AccessExportGeneratedAtUtc { get; private set; }

        private DataSubjectRightsRequest()
        {
        }

        private DataSubjectRightsRequest(
            Guid residentId,
            Guid societyId,
            string requestType,
            string? detail,
            string? requestPayloadJson,
            DateTime requestedAtUtc,
            DateTime slaDueAtUtc)
        {
            ResidentId = residentId;
            SocietyId = societyId;
            RequestType = requestType;
            Detail = detail;
            RequestPayloadJson = requestPayloadJson;
            RequestedAtUtc = requestedAtUtc;
            SlaDueAtUtc = slaDueAtUtc;
            Status = StatusOpen;
        }

        public static DataSubjectRightsRequest Create(
            Guid residentId,
            Guid societyId,
            string requestType,
            int slaDays,
            string? detail = null,
            string? requestPayloadJson = null,
            DateTime? requestedAtUtc = null)
        {
            if (residentId == Guid.Empty)
                throw new ArgumentException("Resident is required.", nameof(residentId));
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));
            ArgumentNullException.ThrowIfNull(requestType);
            if (!IsCreatableType(requestType))
                throw new ArgumentException("Request type must be Correction or Erasure.", nameof(requestType));
            if (slaDays < 1 || slaDays > 365)
                throw new ArgumentOutOfRangeException(nameof(slaDays), "SLA days must be between 1 and 365.");

            var at = NormalizeUtc(requestedAtUtc);
            return new DataSubjectRightsRequest(
                residentId,
                societyId,
                requestType.Trim(),
                TrimOptional(detail, 2000),
                TrimOptional(requestPayloadJson, 8000),
                at,
                at.AddDays(slaDays));
        }

        public bool IsOpenLike =>
            Status is StatusOpen or StatusInProgress;

        public bool IsSlaPaused =>
            SlaPausedAtUtc.HasValue && !SlaResumedAtUtc.HasValue;

        public int SlaRemainingMinutes(DateTime? nowUtc = null)
        {
            var now = NormalizeUtc(nowUtc);
            if (Status is StatusDone or StatusRejected)
                return 0;

            var due = SlaDueAtUtc;
            if (IsSlaPaused && SlaPausedAtUtc.HasValue)
            {
                // Clock frozen: remaining as of pause.
                var remainingAtPause = (int)Math.Ceiling((due - SlaPausedAtUtc.Value).TotalMinutes);
                return Math.Max(0, remainingAtPause);
            }

            return Math.Max(0, (int)Math.Ceiling((due - now).TotalMinutes));
        }

        public void MarkInProgress(DateTime? atUtc = null)
        {
            EnsureNotTerminal();
            var at = NormalizeUtc(atUtc);
            if (string.Equals(Status, StatusOpen, StringComparison.Ordinal))
            {
                Status = StatusInProgress;
                StartedAtUtc = at;
            }
        }

        public void PauseSla(DateTime? atUtc = null)
        {
            EnsureNotTerminal();
            if (IsSlaPaused)
                return;
            var at = NormalizeUtc(atUtc);
            SlaPausedAtUtc = at;
            SlaResumedAtUtc = null;
            if (string.Equals(Status, StatusOpen, StringComparison.Ordinal))
            {
                Status = StatusInProgress;
                StartedAtUtc ??= at;
            }
        }

        public void ResumeSla(DateTime? atUtc = null)
        {
            if (!IsSlaPaused || !SlaPausedAtUtc.HasValue)
                return;
            var at = NormalizeUtc(atUtc);
            var pausedMinutes = (int)Math.Max(0, Math.Ceiling((at - SlaPausedAtUtc.Value).TotalMinutes));
            SlaPausedTotalMinutes += pausedMinutes;
            SlaDueAtUtc = SlaDueAtUtc.AddMinutes(pausedMinutes);
            SlaResumedAtUtc = at;
        }

        public void AttachErasureRequest(Guid erasureRequestId)
        {
            if (erasureRequestId == Guid.Empty)
                throw new ArgumentException("Erasure request id is required.", nameof(erasureRequestId));
            LinkedErasureRequestId = erasureRequestId;
        }

        public void SetAccessExport(string json, DateTime? atUtc = null)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Access export JSON is required.", nameof(json));
            AccessExportJson = json;
            AccessExportGeneratedAtUtc = NormalizeUtc(atUtc);
        }

        public void AppendAdminNote(string? note, DateTime? atUtc = null)
        {
            var trimmed = TrimOptional(note, 1000);
            if (trimmed is null)
                return;
            var at = NormalizeUtc(atUtc).ToString("u");
            var line = $"[{at}] {trimmed}";
            AdminNotes = string.IsNullOrWhiteSpace(AdminNotes)
                ? line
                : $"{AdminNotes}\n{line}";
            if (AdminNotes.Length > 4000)
                AdminNotes = AdminNotes[^4000..];
        }

        public void MarkDone(Guid? actorUserId, string? note, DateTime? atUtc = null)
        {
            EnsureNotTerminal();
            var at = NormalizeUtc(atUtc);
            if (IsSlaPaused)
                ResumeSla(at);
            Status = StatusDone;
            CompletedAtUtc = at;
            DecidedAtUtc = at;
            DecidedByUserId = actorUserId is Guid id && id != Guid.Empty ? id : DecidedByUserId;
            DecisionNote = TrimOptional(note, 1000) ?? DecisionNote;
            StartedAtUtc ??= at;
        }

        public void MarkRejected(Guid actorUserId, string? note, DateTime? atUtc = null)
        {
            EnsureNotTerminal();
            if (actorUserId == Guid.Empty)
                throw new ArgumentException("Decision actor is required.", nameof(actorUserId));
            var at = NormalizeUtc(atUtc);
            if (IsSlaPaused)
                ResumeSla(at);
            Status = StatusRejected;
            CompletedAtUtc = at;
            DecidedAtUtc = at;
            DecidedByUserId = actorUserId;
            DecisionNote = TrimOptional(note, 1000);
            StartedAtUtc ??= at;
        }

        public static bool IsCreatableType(string? requestType) =>
            string.Equals(requestType, TypeCorrection, StringComparison.OrdinalIgnoreCase)
            || string.Equals(requestType, TypeErasure, StringComparison.OrdinalIgnoreCase);

        public static string NormaliseType(string requestType)
        {
            if (string.Equals(requestType, TypeCorrection, StringComparison.OrdinalIgnoreCase))
                return TypeCorrection;
            if (string.Equals(requestType, TypeErasure, StringComparison.OrdinalIgnoreCase))
                return TypeErasure;
            throw new ArgumentException("Request type must be Correction or Erasure.", nameof(requestType));
        }

        private void EnsureNotTerminal()
        {
            if (Status is StatusDone or StatusRejected)
                throw new InvalidOperationException($"Request is already {Status}.");
        }

        private static DateTime NormalizeUtc(DateTime? atUtc)
        {
            var at = atUtc ?? DateTime.UtcNow;
            return at.Kind == DateTimeKind.Utc
                ? at
                : DateTime.SpecifyKind(at.ToUniversalTime(), DateTimeKind.Utc);
        }

        private static string? TrimOptional(string? value, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var trimmed = value.Trim();
            return trimmed.Length <= maxLen ? trimmed : trimmed[..maxLen];
        }
    }
}
