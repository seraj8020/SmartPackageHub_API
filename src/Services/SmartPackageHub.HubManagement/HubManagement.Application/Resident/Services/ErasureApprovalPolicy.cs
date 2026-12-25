using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.HubResidents.Services
{
    /// <summary>
    /// Product default (pending Legal + sample RWA lock): society approval when the resident
    /// is an active member of a live society; otherwise processor may proceed per DPA.
    /// </summary>
    public static class ErasureApprovalPolicy
    {
        public static ErasureApprovalDecision Evaluate(
            Resident resident,
            Society society,
            string origin)
        {
            ArgumentNullException.ThrowIfNull(resident);
            ArgumentNullException.ThrowIfNull(society);

            if (string.Equals(origin, DataSubjectErasureRequest.OriginRetentionPurge, StringComparison.Ordinal))
            {
                return new ErasureApprovalDecision(
                    false,
                    DataSubjectErasureRequest.ReasonRetentionPurge,
                    "Legally required purge after retention expiry — no society approval.");
            }

            if (society.OffboardedAtUtc.HasValue)
            {
                return new ErasureApprovalDecision(
                    false,
                    DataSubjectErasureRequest.ReasonSocietyOffboarded,
                    "Society is fully offboarded — processor may proceed.");
            }

            if (!resident.IsActive || !resident.IsMember)
            {
                return new ErasureApprovalDecision(
                    false,
                    DataSubjectErasureRequest.ReasonResidentInactive,
                    "Resident already removed or inactive — no society approval.");
            }

            return new ErasureApprovalDecision(
                true,
                DataSubjectErasureRequest.ReasonActiveLiveSociety,
                "Resident is an active member of a live society — society approval required.");
        }
    }
}
