# Ops runbook — TRAI / DLT transactional SMS

**Audience:** Ops + compliance owners  
**Related:** ENG-DPDP-09, checklist A1 / A2  
**Product rule:** Resident SMS is **transactional only** — no offers, discounts, or marketing CTAs.  
**Prod deploy todo lists:** [prod-deploy-checklist.md](./prod-deploy-checklist.md) (entire app) · [prod-sms-dlt-deploy-checklist.md](./prod-sms-dlt-deploy-checklist.md) (SMS/DLT deep dive)

---

## 1. Registered template IDs (fill after DLT approval)

Configure under `Fast2Sms` in environment secrets / appsettings (never commit real IDs to public repos).

| Use case | Config key | DLT Message ID | Owner | Registered template text (must match code) |
|----------|------------|----------------|-------|--------------------------------------------|
| Login OTP | `Fast2Sms:DltTemplates:LoginOtp` | _TBD — ops_ | Ops (SMS) | `Smart Package Hub login OTP {#var#}. Valid {#var#} min. Do not share.` |
| Pickup OTP | `Fast2Sms:DltTemplates:PickupOtp` | _TBD — ops_ | Ops (SMS) | `Smart Package Hub OTP {#var#} for AWB {#var#}. Valid {#var#}. Do not share.` |
| Parcel ready / service alert | `Fast2Sms:DltTemplates:ParcelReady` | _TBD — ops_ | Ops (SMS) | `Smart Package Hub alert: {#var#}. Ref: {#var#}. Open the app for details.` |

Also required on DLT routes (`Route=dlt` or `dlt_manual`):

| Setting | Config key | Owner |
|---------|------------|-------|
| Principal Entity (PE) ID | `Fast2Sms:PrincipalEntityId` | Ops (DLT portal) |
| Header / Sender ID | `Fast2Sms:SenderId` (e.g. `SHPOTP`) | Ops (DLT portal) |
| Provider API key | `Fast2Sms:ApiKey` | Eng secrets |

**Code owners (engineering):** Messaging — `Fast2SmsClient`, `TransactionalSmsTemplates`.  
**Compliance owner:** Ops / compliance (this runbook + DLT portal renewals).

Parcel-ready intake, COD approval alerts, and return-requested alerts all share the **ParcelReady** template ID (service-alert wording; variable 1 = summary, variable 2 = AWB / package ref).

---

## 2. Fail-closed behaviour

When `Fast2Sms:Route` is `dlt` / `dlt_manual` and SMS is enabled:

- Missing **PE**, **SenderId**, or **template Message ID** for the use case → **do not send**.
- Error is logged at **Error** for ops (`TRAI/DLT fail-closed…`).
- Promotional / marketing wording in the body → **do not send** (same fail-closed path).

Dev/QA may use `Route=q` with SMS disabled or test keys; production / UAT DLT must use `Route=dlt` and filled template IDs.

---

## 3. WhatsApp fallback

If SMS submit fails and `WhatsAppFallback:Enabled=true`, the outbound worker may enqueue a WhatsApp fallback using the same transactional body (no separate promo channel).

- Documented as a subprocessor in [subprocessors.md](./subprocessors.md).
- Gateway URL: `WhatsAppFallback:WebhookUrl` (when empty, fallback is logged only).

---

## 4. Ops checklist when rotating templates

1. Register / update template on DLT portal (PE + header + template text).
2. Set the new Message ID in secrets for the matching `DltTemplates` key.
3. Confirm code body in `TransactionalSmsTemplates` still matches the registered text (variable order).
4. Send one Login OTP, one Pickup OTP, and one Parcel-ready smoke test on UAT.
5. Confirm Seq/logs show no `TRAI/DLT fail-closed` errors.

---

## 5. Product guidelines pointer

See [product-transactional-sms-guidelines.md](./product-transactional-sms-guidelines.md) — promotional copy is forbidden on transactional SMS.
