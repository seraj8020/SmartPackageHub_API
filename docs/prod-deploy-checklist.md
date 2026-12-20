# Production deploy checklist — entire Smart Package Hub

**Shareable PDF:** [SmartPackageHub-Production-Deploy-Checklist.pdf](./SmartPackageHub-Production-Deploy-Checklist.pdf)  
(Regenerate with `python docs/_gen_prod_checklist_pdf.py`.)

**Audience:** Eng + Ops  
**Scope:** API, workers, UI, mobile, infra, compliance config  
**Rule:** Put secrets in `appsettings.Production.Secrets.json`, env vars, or vault — **never commit** real passwords, API keys, PE/template IDs, or SMTP credentials.

Deep dives:
- SMS / TRAI-DLT only → [prod-sms-dlt-deploy-checklist.md](./prod-sms-dlt-deploy-checklist.md)
- DLT runbook → [ops-trai-dlt-sms-runbook.md](./ops-trai-dlt-sms-runbook.md)
- GCP bring-up → [deploy-gcp.md](./deploy-gcp.md)
- DPDP readiness → [dpdp-readiness-checklist.md](./dpdp-readiness-checklist.md)

---

## 0. Pre-flight (infra & access)

- [ ] Production host / GCP project / DNS ready (`api.smartpackagehub.com`, `app.smartpackagehub.com`)
- [ ] TLS / HTTPS certificates live
- [ ] Postgres production database created; backups scheduled
- [ ] Redis production instance available (required for outbound SMS queue)
- [ ] Seq reachable from API/workers (`docker compose` starts `sph-seq`; UI is bound to `127.0.0.1:8081`)
- [ ] Deploy SSH / CI secrets configured (`GCP_VM_HOST`, `GCP_VM_USER`, `GCP_SSH_KEY`, etc.)
- [ ] `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Copy secrets from `appsettings.Production.Secrets.json.example` → real secrets file / vault

---

## 1. Core API — hosting & data

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | DB connection | `DbContextSettings:ConnectionString` | Prod Postgres; strong password; pooling on |
| [ ] | Redis | `RedisConnectionString:Redis` | Prod Redis (+ password if required) |
| [ ] | CORS | `CorsOrigin` | `https://app.smartpackagehub.com` (exact UI origin) |
| [ ] | Allowed hosts | `AllowedHosts` | `smartpackagehub.com;*.smartpackagehub.com` |
| [ ] | EF migrations | — | Applied on prod DB before traffic |
| [ ] | Seed / PlatformAdmin | — | Audit actor user exists (see retention below) |
| [ ] | Swagger | `swagger:enabled` | `false` |
| [ ] | Logging | `Logging` / `Serilog` | Warning+ in prod; Seq at `http://seq:5341` |
| [ ] | Traces | `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://seq:5341/ingest/otlp/v1/traces` |
| [ ] | Seq UI | host port `8081` | Bound to `127.0.0.1` only; open with an SSH tunnel |
| [ ] | Correlation | response header `X-Correlation-Id` | Present on API responses; search the same value in Seq |
| [ ] | Ops alerts | `OpsJobAlerts:AlertEmail` / `AlertWebhookUrl` | Set so health failures and 5xx spikes notify ops |
| [ ] | Health watcher | `sph-ops-watch` | Running; logs `OPS ALERT` if `/healthz` stays down |

---

## 2. Feature flags & auth

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Login OTP via SMS | `FeatureFlags:SmsOtp` | `true` |
| [ ] | Cash on delivery | `FeatureFlags:CashOnDelivery` | `true` only if COD is live |
| [ ] | Fixed test OTP | `Auth:FixedLoginOtp` | `""` (empty — never a fixed code) |
| [ ] | Login OTP TTL | `Auth:LoginOtpTtlMinutes` | `10` (or agreed; match DLT template) |

---

## 3. SMS / TRAI-DLT (transactional only)

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable provider | `Fast2Sms:Enabled` | `true` |
| [ ] | API key | `Fast2Sms:ApiKey` | Live Fast2SMS key |
| [ ] | Base URL | `Fast2Sms:BaseUrl` | `https://www.fast2sms.com` |
| [ ] | Route | `Fast2Sms:Route` | `dlt` |
| [ ] | Principal Entity ID | `Fast2Sms:PrincipalEntityId` | From DLT portal |
| [ ] | Sender / header | `Fast2Sms:SenderId` | Approved transactional header (e.g. `SHPOTP`) |
| [ ] | Login OTP template | `Fast2Sms:DltTemplates:LoginOtp` | Approved Message ID |
| [ ] | Pickup OTP template | `Fast2Sms:DltTemplates:PickupOtp` | Approved Message ID |
| [ ] | Parcel ready template | `Fast2Sms:DltTemplates:ParcelReady` | Approved Message ID |
| [ ] | Legacy single ID | `Fast2Sms:DltMessageId` | Leave empty if per-template IDs set |
| [ ] | Rate limit | `Fast2Sms:MaxSendsPerSecond` | `1` unless provider allows more |
| [ ] | Outbound queue key | `OutboundMessageQueue:RedisListKey` | e.g. `sph:outbound-messages` |
| [ ] | Workers running | — | `OutboundMessageWorker` (+ intake worker) healthy |

**DLT portal prerequisites:** PE approved, header approved, three templates approved with texts in the SMS checklist. Missing PE/header/template → **fail closed** (no send).

### SMS abuse protection

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | India only | `SmsPumpingProtection:RestrictToIndia` | `true` |
| [ ] | reCAPTCHA | `SmsPumpingProtection:RecaptchaRequired` | `true` |
| [ ] | reCAPTCHA secret | `SmsPumpingProtection:RecaptchaSecretKey` | Google secret |
| [ ] | Min score / rate windows | `RecaptchaMinScore`, `MaxRequestsPerIp`, etc. | Defaults OK unless ops changes |

### WhatsApp fallback (optional)

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable | `WhatsAppFallback:Enabled` | `true` only if BSP ready; else `false` |
| [ ] | Webhook | `WhatsAppFallback:WebhookUrl` | BSP URL or empty (log-only) |
| [ ] | DPA / subprocessors | — | Update if WhatsApp is live |

---

## 4. Email (SMTP / HTTP)

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable | `Email:Enabled` | `true` |
| [ ] | From | `Email:FromAddress` | `noreply@smartpackagehub.com` |
| [ ] | Display name | `Email:FromDisplayName` | `Smart Package Hub` |
| [ ] | Transport | `Email:Transport` | `http`, `smtp`, or `both` |
| [ ] | HTTP provider | `Email:HttpProvider` | e.g. `zeptomail` |
| [ ] | HTTP URL | `Email:HttpUrl` | Provider send URL |
| [ ] | HTTP API key | `Email:HttpApiKey` | Secret |
| [ ] | SMTP host | `Email:SmtpHost` | e.g. `smtppro.zoho.in` |
| [ ] | SMTP port | `Email:SmtpPort` | `587` |
| [ ] | SMTP user | `Email:SmtpUsername` | Mailbox user |
| [ ] | SMTP password | `Email:SmtpPassword` | Secret |
| [ ] | SSL | `Email:UseSsl` | `true` |
| [ ] | SPF/DKIM/DMARC | — | DNS records for sending domain |

---

## 5. Data retention & purge (DPDP)

### 5a. Delivered package retention

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable job | `RetentionPurge:Enabled` | `true` when ready for automated purge |
| [ ] | Poll interval | `RetentionPurge:PollMinutes` | `60` |
| [ ] | Default months | `RetentionPurge:DefaultRetentionMonths` | `24` (or `12` if DPA says so; clamp 12–24) |
| [ ] | Post action | `RetentionPurge:DefaultPostRetentionAction` | `Anonymise` (or `HardDelete` if Legal agrees) |
| [ ] | Batch size | `RetentionPurge:BatchSize` | `100` |
| [ ] | Audit actor | `RetentionPurge:AuditActorUserId` | Seeded PlatformAdmin GUID (e.g. `33333333-3333-4333-8333-333333333333`) — must exist in DB |

### 5b. Pickup OTP retention

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable job | `OtpRetentionPurge:Enabled` | `true` |
| [ ] | Poll interval | `OtpRetentionPurge:PollMinutes` | `60` |
| [ ] | Grace after delivery | `OtpRetentionPurge:PostDeliveryGraceDays` | `7` |
| [ ] | Batch size | `OtpRetentionPurge:BatchSize` | `500` |
| [ ] | Audit actor | `OtpRetentionPurge:AuditActorUserId` | Same PlatformAdmin GUID as above |

### 5c. Ops alerts for jobs

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Alert email | `OpsJobAlerts:AlertEmail` | Ops mailbox |
| [ ] | Alert webhook | `OpsJobAlerts:AlertWebhookUrl` | Optional Slack/Teams/etc. |

---

## 6. Consent, support, privacy

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Notice version | `ConsentNotice:NoticeVersion` | Matches live notice (bump on copy change) |
| [ ] | Policy version | `ConsentNotice:PolicyVersion` | Matches Privacy Policy |
| [ ] | Policy URL | `ConsentNotice:PrivacyPolicyUrl` | `https://smartpackagehub.com/privacy-policy.html` |
| [ ] | Data-rights SLA days | `DataRights:SlaDays` | `30` calendar days to fulfil; pauses on erase approval wait |
| [ ] | Data-rights acknowledgement | `DataRights:AcknowledgeBusinessDays` | `2` business days to acknowledge Access, Correction, or Erasure |
| [ ] | Support email | `ResidentSupport:SupportEmail` | Live support inbox |
| [ ] | Support phone | `ResidentSupport:SupportPhone` | Optional |

---

## 7. Parcel photo storage

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Provider | `ParcelPhotoStorage:Provider` | `Gcs` (not `Local`) |
| [ ] | Bucket | `ParcelPhotoStorage:Bucket` | Prod GCS bucket |
| [ ] | Prefix | `ParcelPhotoStorage:ObjectPrefix` | e.g. `prod/` |
| [ ] | IAM | — | Runtime SA can read/write bucket; encryption OK |

---

## 8. Analytics

| Done | Setting | Config key | Prod expectation |
|------|---------|------------|------------------|
| [ ] | Enable rollup | `AnalyticsRollup:Enabled` | `true` if dashboards need it |
| [ ] | Schedule (UTC) | `RunAfterHourUtc` / `RunAfterMinuteUtc` | Agreed off-peak window |
| [ ] | Check interval | `CheckIntervalMinutes` | `5` |

---

## 9. Web UI (SmartPackageHub_UI)

| Done | Item | Where | Prod expectation |
|------|------|-------|------------------|
| [ ] | Mode | `VITE_MODE` / `.env.production` | `production` |
| [ ] | API base URL | `VITE_API_BASE_URL` | `https://api.smartpackagehub.com` |
| [ ] | No local test OTP | `VITE_USE_LOCAL_TEST_OTP` | unset / false |
| [ ] | Privacy policy hosted | `public/privacy-policy.html` | Live on marketing/app domain |
| [ ] | Build & CDN/host | — | Production build deployed; cache purged if needed |

---

## 10. Mobile (SmartPackageHub_Mobile)

| Done | Item | Where | Prod expectation |
|------|------|-------|------------------|
| [ ] | API base URL | `EXPO_PUBLIC_API_BASE_URL` / EAS profile | Prod API HTTPS URL |
| [ ] | Privacy policy URL | `EXPO_PUBLIC_PRIVACY_POLICY_URL` | Live policy URL |
| [ ] | Store listing / privacy disclosures | — | Match live policy |
| [ ] | Prod build profile | `eas.json` | Production channel; no QA host |

---

## 11. Compliance / launch gates (non-config)

- [ ] Society DPA / processor terms (where required)
- [ ] Subprocessor list reviewed ([subprocessors.md](./subprocessors.md))
- [ ] TRAI templates registered; no promo on transactional SMS
- [ ] Retention schedule disclosed in Privacy Policy
- [ ] Ops know erase / society-approval flow
- [ ] Incident / breach contact path defined

---

## 12. Example Production secrets skeleton

```json
{
  "DbContextSettings": {
    "ConnectionString": "Host=<PROD_PG>;Port=5432;Database=smartpackagehub;Username=<USER>;Password=<SECRET>;Pooling=true;"
  },
  "RedisConnectionString": {
    "Redis": "<PROD_REDIS>"
  },
  "CorsOrigin": "https://app.smartpackagehub.com",
  "FeatureFlags": {
    "CashOnDelivery": true,
    "SmsOtp": true
  },
  "Auth": {
    "FixedLoginOtp": "",
    "LoginOtpTtlMinutes": 10
  },
  "Fast2Sms": {
    "Enabled": true,
    "ApiKey": "<FAST2SMS_LIVE_KEY>",
    "Route": "dlt",
    "PrincipalEntityId": "<PE_ID>",
    "SenderId": "<HEADER>",
    "DltTemplates": {
      "LoginOtp": "<ID>",
      "PickupOtp": "<ID>",
      "ParcelReady": "<ID>"
    },
    "MaxSendsPerSecond": 1
  },
  "WhatsAppFallback": {
    "Enabled": false,
    "WebhookUrl": ""
  },
  "SmsPumpingProtection": {
    "RestrictToIndia": true,
    "RecaptchaRequired": true,
    "RecaptchaSecretKey": "<RECAPTCHA_SECRET>"
  },
  "Email": {
    "Enabled": true,
    "Transport": "both",
    "HttpProvider": "zeptomail",
    "HttpUrl": "<EMAIL_HTTP_URL>",
    "HttpApiKey": "<EMAIL_HTTP_KEY>",
    "FromAddress": "noreply@smartpackagehub.com",
    "FromDisplayName": "Smart Package Hub",
    "SmtpHost": "<SMTP_HOST>",
    "SmtpPort": 587,
    "SmtpUsername": "<SMTP_USER>",
    "SmtpPassword": "<SMTP_PASSWORD>",
    "UseSsl": true
  },
  "ParcelPhotoStorage": {
    "Provider": "Gcs",
    "Bucket": "<PROD_BUCKET>",
    "ObjectPrefix": "prod/"
  },
  "RetentionPurge": {
    "Enabled": true,
    "PollMinutes": 60,
    "DefaultRetentionMonths": 24,
    "DefaultPostRetentionAction": "Anonymise",
    "BatchSize": 100,
    "AuditActorUserId": "33333333-3333-4333-8333-333333333333"
  },
  "OtpRetentionPurge": {
    "Enabled": true,
    "PollMinutes": 60,
    "PostDeliveryGraceDays": 7,
    "BatchSize": 500,
    "AuditActorUserId": "33333333-3333-4333-8333-333333333333"
  },
  "OpsJobAlerts": {
    "AlertEmail": "<OPS_EMAIL>",
    "AlertWebhookUrl": ""
  },
  "ConsentNotice": {
    "NoticeVersion": "2026-12-18b",
    "PolicyVersion": "2026-12-18b",
    "PrivacyPolicyUrl": "https://smartpackagehub.com/privacy-policy.html"
  },
  "ResidentSupport": {
    "SupportEmail": "hello@byonverse.com",
    "SupportPhone": ""
  }
}
```

---

## 13. Post-deploy smoke tests

- [ ] UI loads; login/CORS OK against prod API
- [ ] Resident login OTP SMS delivered (India number)
- [ ] Pickup OTP SMS + parcel-ready SMS delivered
- [ ] No `TRAI/DLT fail-closed` errors in Seq for happy path
- [ ] Ops/support email sends (ticket or test mail)
- [ ] Package photo upload to GCS succeeds
- [ ] Retention / OTP purge workers start without crash (check logs)
- [ ] Mobile app (prod build) hits prod API
- [ ] Swagger not publicly exposed
- [ ] Fixed login OTP cannot be used (`FixedLoginOtp` empty)

---

## 14. Owners

| Area | Owner | Done |
|------|-------|------|
| Infra / DNS / TLS / DB / Redis | Eng | [ ] |
| Fast2SMS + DLT PE/header/templates | Ops + Eng | [ ] |
| Email (Zoho / ZeptoMail) | Ops + Eng | [ ] |
| GCS photos | Eng | [ ] |
| Retention / OTP purge enablement | Eng + Legal/Ops | [ ] |
| UI / mobile prod builds | Eng | [ ] |
| Privacy / DPA / subprocessors | Legal + Ops | [ ] |
