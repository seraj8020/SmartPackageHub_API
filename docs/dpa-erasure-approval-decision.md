# Product decision: resident erase & society approval (US-SPH-04)

**Status:** Product default recommendation — **not production-locked**  
**Pending:** Legal + sample RWA review before production lock  
**Last updated:** 17 December 2026

## Roles
- **Data fiduciary:** Housing society / RWA  
- **Data processor:** Byonverse / Smart Package Hub (SPH)

## Default rule
| Situation | Society approval |
|-----------|------------------|
| Resident is an **active member** of a **live** society | **Required** — request sits `AwaitingSocietyApproval`; SLA **paused** until Approve/Reject |
| Resident already removed / inactive | **Not required** — soft erase after resident confirm + system checks |
| Society fully **offboarded** (`OffboardedAtUtc` set) | **Not required** |
| Legally required purge after retention expiry (automated) | **Not required** (`Origin=RetentionPurge`) |

## Soft erase (this delivery)
Anonymize resident PII, deactivate account/sessions, audit. Package/photo GCS purge deferred (ENG-DPDP-03).

## Surfaces
- Resident: Mobile app only (Privacy & data)  
- Society/platform admin: Admin portal **Data rights** queue (Approve / Reject)

## Audit
Approve / Reject / Requested / Completed actions written to `AuditLogs` (`EntityName = DataSubjectErasureRequest`).
