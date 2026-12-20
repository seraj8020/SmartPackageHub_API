# Society offboard runbook

**Audience:** platform ops, platform admin, engineering  
**Last updated:** 19 December 2026  
**Related:** [dpa-erasure-approval-decision.md](./dpa-erasure-approval-decision.md)

This runbook is the sequence for resident erase residue and whole-society exit. Cool-off and wipe require an authorised **platform admin** plus typed confirmation of the society name. Do not use `DELETE /societies/{id}` for this story.

## Retention periods

| Rule | Period |
|------|--------|
| Resident erase | After approval, operational PII is removed immediately. In-flight parcels keep tower / flat / AWB until handover or return close, then anonymise. Audit residue: ids and timestamps. |
| Society cool-off | **30–90 days**, set in the DPA. Product default **60 days**. |
| Delivered package metadata | 12–24 months (unchanged). |

## Sequence

1. **Request** — Society or legal asks to exit. Record the request outside the product if needed.
2. **Export** — Platform admin opens Admin portal → **Societies** → Offboard → **Export pack**. Download the JSON pack (residents, staff, packages, consents, rights requests, support tickets, audit). Cool-off cannot start until an export exists.
3. **Confirm** — Platform admin types the society name. Set cool-off days (30–90).
4. **Soft-block** — Starting cool-off sets `OffboardedAtUtc`. Resident OTP login, staff login, society-admin login, and new intake fail closed. Existing resident/staff/society-admin sessions are blocked. Platform admin can still read data and audit.
5. **Cool-off** — Wait until `CoolOffEndsAtUtc`. Do not wipe early. The product does **not** auto-wipe.
6. **Wipe** — After cool-off ends, platform admin types the society name again and confirms wipe. SPH anonymises residents, staff linked only to that society, packages, photos, tickets, and society contact details. Audit logs stay.
7. **Audit close** — Confirm Admin **Audit trail** or the Societies offboard panel shows `SocietyOffboardExport`, `SocietyOffboardCoolOffStarted`, and `SocietyOffboardWiped`.

## Resident erase (separate from society exit)

1. Resident submits erase on Mobile → Profile → **Privacy & data**.
2. Society admin Approve / Reject on Admin **Data rights** when the society is live.
3. On completion SPH anonymises the account, purges operational PII, signs the resident out, and writes `ResidentOperationalPiiPurged`.

## Audit

Each step writes `AuditLogs` with actor, society, timestamp, confirmation name, export id, cool-off end, and wipe counts. Do not put names, phones, photos, or OTPs in audit details.
