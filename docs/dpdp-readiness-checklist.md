# DPDP readiness checklist — Smart Package Hub (India)

**Audience:** product, engineering, society ops, legal  
**Scope:** Launching SPH for Indian housing societies / RWAs  
**Law focus:** Digital Personal Data Protection Act, 2023 (DPDP) + Rules; adjacent TRAI/DLT, IT Act  
**Disclaimer:** Operational readiness checklist only — **not legal advice**. Confirm with counsel before production scale.

**Last reviewed:** 2 December 2026  
**Target readiness window:** prepare now; many ordinary fiduciary duties are expected to apply in force around **13 May 2027** (phased commencement — verify latest Gazette / counsel).

---

## 1. Roles (who is liable for what)

| Role | Likely party | Notes |
|------|----------------|-------|
| **Data Fiduciary** | Housing society / RWA / managing committee | Decides why/how resident & package data is used |
| **Data Processor** | Byonverse / Smart Package Hub | Processes on society instructions under contract |
| **Data Principal** | Residents, tenants, authorized collectors, hub staff (as individuals) | Rights holders |

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| R1 | Written **processor / DPA** with each society (purpose, security, breach notice, retention, subprocessors, audit assist) | ❌ Not done | Legal + Ops | Blocker for multi-society production |
| R2 | Product copy + contracts state society is fiduciary, SPH is processor (unless joint purposes) | ⚠️ Partial | Legal + Product | Privacy Policy currently “we operate” — refine |
| R3 | Subprocessor list (cloud DB, object storage, SMS/WhatsApp, push, analytics) maintained & disclosed | ⚠️ Partial | Eng + Legal | See [subprocessors.md](./subprocessors.md) (Fast2SMS + WhatsApp fallback documented); still link from DPA / Privacy Policy |
| R4 | Society onboarding pack: notice template for residents, staff AUP, collector rules | ⚠️ Partial | Ops + Legal | Support SLA targets for onboarding: `docs/support-sla-onboarding.md` |

---

## 2. Personal data map (what SPH processes)

| Category | Examples in SPH | Sensitivity |
|----------|-----------------|-------------|
| Identity / contact | Name, mobile, tower/wing, flat, staff IDs | High |
| Logistics | Courier, AWB/tracking, shelf codes, status, vacation holds | Medium–High |
| Auth / security | Login OTP, pickup OTP/QR | High |
| Images / evidence | Arrival photos, damage photos, POD photo, signature | High |
| Third parties | Authorized collector name/phone/note | High |
| Support | Tickets, FAQ interactions | Medium |
| Device / tech | App version, crash/diagnostics, notification prefs | Medium |

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| D1 | Living **data inventory** (field → purpose → lawful basis → retention → systems) | ❌ Not done | Eng + Legal | Start from API entities + GCS |
| D2 | Mark fields that are **optional** vs required for core mailroom service | ❌ Not done | Product | Avoid bundling optional uses into core consent |
| D3 | Confirm **data residency** (DB + photo buckets region) and document transfers | ⚠️ Unknown | Eng | Prefer India region for society comfort |

---

## 3. Notice & consent (DPDP)

DPDP expects processing for a **lawful purpose** with **consent** and/or allowed **legitimate uses** (e.g. data voluntarily provided for a specified purpose). Consent must be free, specific, informed, unconditional, unambiguous; withdraw as easy as give. Notice should be **standalone**, itemised, purpose-specific (see Rules).

### What exists today

- [x] Hosted Privacy Policy (`SmartPackageHub_UI/public/privacy-policy.html`)
- [x] Resident login checkbox: Terms + Privacy (Mobile + UI)
- [x] Standalone DPDP-style notice (itemised data + purpose + withdraw link) — Mobile + UI
- [x] Granular consents (marketing / analytics separate from core service)
- [ ] Easy in-app withdraw / revoke

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| N1 | Replace pilot-only policy wording for production societies | ⚠️ Partial | Legal + Product | Keep pilot banner only on QA builds |
| N2 | Standalone **privacy notice** UI before/at first login (itemised + purposes) | ✅ Done (SPH-116) | Product + Mobile/UI | Register + login + version gate |
| N3 | Split **core service** consent from optional (analytics, marketing SMS) | ✅ Done (SPH-116) | Product | Optional toggles not required for parcels |
| N4 | Record consent event (who, when, version of notice/policy) | ✅ Done (SPH-116) | Eng | `ConsentLogs` + channel Web/Mobile |
| N5 | Withdraw path as easy as accept (settings toggle + API) | ❌ Not done | Eng + Product | |
| N6 | Staff / admin onboarding acknowledgement of data handling duties | ❌ Not done | Ops | |

---

## 4. Purpose limitation & minimization

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| P1 | Document purpose for each photo type (arrival / damage / POD) | ⚠️ Partial | Product | Policy lists them; staff SOPs needed |
| P2 | Stop collecting fields not needed for mailroom (review OCR/intake extras) | ⚠️ Ongoing | Eng + Product | |
| P3 | Hide shelf codes from residents if not required for service UX | ✅ Done (QA/product choice) | Product | Staff still need slots |
| P4 | Mask staff-facing pickup OTP display (`XXX 363`); store/send full OTP unchanged | ✅ Done (QA) | Eng | Intake receipt + handover regenerate |
| P5 | Authorized collector: notice that resident is sharing another person’s data; age gate | ❌ Not done | Product + Legal | |

---

## 5. Security & access control

### What exists today

- Society-scoped staff access patterns in APIs
- Auth sessions for staff/residents
- OTP masking on staff UI (display only)
- Secure storage of photos (GCS) — confirm IAM/encryption in runbooks

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| S1 | Least-privilege roles (intake-only vs handover vs admin) reviewed | ⚠️ Partial | Eng | Tighten if staff see all societies |
| S2 | Access / audit logs for package photo views & OTP regenerate | ⚠️ Partial | Eng | Extend AuditLog coverage |
| S3 | Staff offboarding: revoke society membership same day | ⚠️ Ops | Ops + Eng | Checklist + admin UI |
| S4 | Secrets, DB, buckets: encryption at rest, TLS, no shared prod creds in chat | ⚠️ Ops | Eng | Align with `docs/deploy-gcp.md` |
| S5 | Penetration / vulnerability cadence for production | ❌ Not done | Eng + Sec | Before wide launch |
| S6 | Device policy for hub tablets/phones (MDM / screen lock / no personal WhatsApp export) | ❌ Not done | Ops | |

---

## 6. Retention, deletion & resident rights

### What exists today

- Privacy Policy: retain “as long as needed”; email for access/correction/deletion
- No automated purge jobs documented in product

### Suggested default schedule (confirm with counsel / society)

| Data | Suggested retention | Action after |
|------|---------------------|--------------|
| Login / pickup OTPs | Login: cache TTL (≤24h, default 10m); Pickup: 7 days after Delivered + unused expired | Auto-expire / purge (`OtpRetentionPurge`) |
| Arrival / damage photos | e.g. 90 days after Delivered (or society rule) | Delete from GCS + DB refs |
| POD photo / signature | e.g. 180 days or dispute window | Archive or delete |
| Delivered package metadata | e.g. 12–24 months | Anonymise or delete |
| Authorized collector | Until revoked + short grace | Delete on revoke |
| Support tickets | e.g. 24 months | Archive |

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| T1 | Publish retention schedule in policy + DPA | ✅ Partial | Legal + Product | Delivered pkgs 12–24 mo (default 24) stated in privacy policy + consent; DPA still to confirm |
| T2 | Implement scheduled purge jobs (OTP, photos, delivered pkgs) | ✅ Partial | Eng | Delivered-package + OTP RetentionPurge workers + AuditLog + OpsJobAlerts; photo-only clock still open |
| T3 | Society “offboard” / wipe request runbook | ✅ Eng | Ops + Eng | See `society-offboard-runbook.md`; cool-off 30–90 days (default 60) |
| T4 | In-app or ticketed **rights request** (access / correct / erase / withdraw) with SLA | ✅ Eng | Unified `DataSubjectRightsRequests` records received / acknowledged / due / completed. Default acknowledge 2 business days, fulfil 30 calendar days, pause while erase waits on society approval. Admin dashboard highlights overdue. Completion stores export delivered / corrected / erased / rejected with reason. See `dpa-erasure-approval-decision.md` |
| T5 | Exportable resident data pack (machine-readable) | ✅ Partial | Eng | Completing an Access request attaches a JSON pack of resident identity and society |
| T6 | Correct flat/phone via resident or admin without support-only path | ⚠️ Partial | Product | Admin can edit; self-serve limited |

---

## 7. Breach & incident response

### Checklist

| ID | Item | Status | Owner | Notes / ticket |
|----|------|--------|-------|----------------|
| B1 | Incident response playbook (detect → contain → assess → notify society → Board if required) | ❌ Not done | Legal + Eng | |
| B2 | Contractual breach notify window to society (e.g. 24–72h) | ❌ Not done | Legal | In DPA |
| B3 | Contact tree (on-call, society admin, counsel) | ❌ Not done | Ops | |
| B4 | Post-incident retention of forensic logs | ❌ Not done | Eng | |

---

## 8. Adjacent India compliance (not only DPDP)

| ID | Area | Item | Status | Owner |
|----|------|------|--------|-------|
| A1 | **TRAI / DLT** | PE registration, headers, templates for OTP + service SMS | ⚠️ Ops fill IDs | Ops + Eng — fail-closed + [ops-trai-dlt-sms-runbook.md](./ops-trai-dlt-sms-runbook.md) |
| A2 | **TRAI** | No promotional content mixed into transactional/service SMS | ✅ Eng + Product | [product-transactional-sms-guidelines.md](./product-transactional-sms-guidelines.md) |
| A3 | **IT Act 2000** | Reasonable security practices for sensitive personal data until DPDP fully enforced | ⚠️ Ongoing | Eng + Legal |
| A4 | **Payments** | PhonePe / store listing privacy & disclosures if payments expand | ⚠️ Pilot | Product |
| A5 | **Society bylaws** | Mailroom SOP + resident circular that SPH is in use | ❌ Not done | Society Ops |

---

## 9. Engineering ticket backlog (suggested)

Use these as GitHub / Linear issues; link PR IDs when done.

1. **ENG-DPDP-01** — `ConsentLog` entity + API: notice version, timestamp, channel, principal id  
2. **ENG-DPDP-02** — Standalone privacy notice screen (Mobile + UI) with withdraw entry point  
3. **ENG-DPDP-03** — Retention config + purge job for OTPs, photos (GCS), delivered packages — **delivered packages + pickup OTP purge shipped** (7-day post-delivery grace, unused expired, ops alerts); photo-only schedule still open  

 
4. **ENG-DPDP-04** — Resident rights request API + admin queue (access / correct / erase / withdraw) — **shipped** (`DataSubjectRightsRequests`, acknowledgement + fulfilment clocks, access pack, Mobile + Admin queue, overdue dashboard)  
5. **ENG-DPDP-05** — Audit events: photo access, OTP regenerate, collector authorize/revoke — **shipped** (sensitive `AuditLogs` for photo capture/view/signed URL, pickup OTP generate/regenerate without the code, POD/delivery, collector add/revoke, consent accept/withdraw, rights status, resident access export and society export; admin Audit trail search)  
6. **ENG-DPDP-06** — Authorized-collector disclosure copy + optional collector age confirmation  
7. **ENG-DPDP-07** — Subprocessor & region appendix page linked from Privacy Policy  
8. **ENG-DPDP-08** — Society offboard / data export + delete admin action — **shipped** (export, cool-off soft-block, confirmed wipe, audit)  
9. **ENG-DPDP-09** — Document TRAI template IDs in ops runbook; fail closed if unregistered — **shipped** (runbook + `Fast2Sms:DltTemplates` + fail-closed `Fast2SmsClient`); ops must paste approved Message IDs into secrets  

10. **ENG-DPDP-10** — Security review before first paid / multi-society production cutover  

---

## 10. Launch gates

### Pilot / limited society (current)

- [x] Privacy Policy published  
- [x] Login agreement checkbox  
- [x] Staff OTP display masking (QA)  
- [ ] Society knows they are fiduciary; informal processing terms accepted  
- [ ] TRAI/DLT verified for SMS actually sent (code fail-closed + runbook ready; ops PE/template IDs still required)  

### Production multi-society

- [ ] Signed DPA / processor agreement per society (**R1**)  
- [ ] Standalone notice + consent logging (**N2**, **N4**)  
- [ ] Retention schedule live in policy + purge jobs (**T1**, **T2**)  
- [ ] Rights request path with SLA (**T4**)  
- [ ] Incident playbook + notify clause (**B1**, **B2**)  
- [ ] Counsel sign-off on Privacy Policy + notice  

---

## 11. Related files in this monorepo set

| Artifact | Path |
|----------|------|
| Privacy Policy (web) | `SmartPackageHub_UI/public/privacy-policy.html` |
| Resident login consent UI | `SmartPackageHub_Mobile` / `SmartPackageHub_UI` `ResidentOtpLoginScreen` |
| OTP mask util | `SmartPackageHub_Mobile/src/shared/utils/maskPickupOtp.ts` (and UI twin) |
| Deploy / infra notes | `SmartPackageHub_API/docs/deploy-gcp.md` |

---

## 12. Status legend

| Symbol | Meaning |
|--------|---------|
| ✅ Done | Implemented in product / process |
| ⚠️ Partial / confirm | Exists in part or needs verification |
| ❌ Not done | Required for strong DPDP / launch readiness |

Update this file when items move; bump **Last reviewed** date.
