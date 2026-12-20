# Product decision: resident erase & society approval (US-SPH-04)

**Status:** Product default recommendation — **not production-locked**  
**Pending:** Legal + sample RWA review before production lock  
**Last updated:** 19 December 2026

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

## Resident erase (this delivery)
After approval: anonymise resident/user PII, deactivate sessions, purge operational PII (packages, photos, OTPs, tickets). Keep minimal audit residue (ids, timestamps, decision). In-flight parcels keep tower/flat/AWB until handover or return close.

## Society offboard (DPA schedule)
1. Export pack first.  
2. Platform admin confirmation starts cool-off and soft-blocks resident/staff/society-admin access.  
3. Cool-off is **30–90 days** as set in the DPA (product default **60**).  
4. After cool-off, platform admin confirmation wipes/anonymises society-scoped data. No automatic wipe.  
5. Each step is audited. See [society-offboard-runbook.md](./society-offboard-runbook.md).

## Surfaces
- Resident: Mobile app only (Privacy & data)  
- Society/platform admin: Admin portal **Data rights** queue (Approve / Reject)

## Audit
Approve / Reject / Requested / Completed actions written to `AuditLogs` (`EntityName = DataSubjectErasureRequest`).
