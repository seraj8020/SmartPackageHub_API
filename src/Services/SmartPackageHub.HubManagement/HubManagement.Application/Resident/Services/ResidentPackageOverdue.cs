using HubManagement.Core.Hubs.Models;

namespace HubManagement.Application.HubResidents.Services
{
    /// <summary>
    /// Resident overdue flag: a shelved package is overdue after the society threshold
    /// (default 24h) measured from ready-for-pickup / shelf time.
    /// </summary>
    public static class ResidentPackageOverdue
    {
        public const int DefaultOverdueAfterHours = 24;

        public static (bool IsOverdue, int HeldHours, int OverdueDays) Evaluate(
            PackageStatus status,
            DateTime receivedAtUtc,
            DateTime? shelfAssignedAtUtc,
            int overdueAfterHours,
            DateTime nowUtc)
        {
            if (status != PackageStatus.Shelved)
                return (false, 0, 0);

            var thresholdHours = overdueAfterHours < 1 ? DefaultOverdueAfterHours : overdueAfterHours;
            var waitingSinceUtc = DateTime.SpecifyKind(shelfAssignedAtUtc ?? receivedAtUtc, DateTimeKind.Utc);
            var now = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
            var heldSpan = now - waitingSinceUtc;
            var heldHours = (int)Math.Max(0, heldSpan.TotalHours);
            var isOverdue = heldHours >= thresholdHours;
            var overdueDays = isOverdue ? (int)Math.Max(1, Math.Floor(heldSpan.TotalDays)) : 0;
            return (isOverdue, heldHours, overdueDays);
        }
    }
}
