# Production deploy checklist — TRAI/DLT SMS & related config

**Full app checklist (DB, email, retention, UI, mobile, etc.):** [prod-deploy-checklist.md](./prod-deploy-checklist.md)

Use this before flipping SMS live on **Production**. Fill values in secrets / env overlays — **do not commit** real PE, API keys, or template IDs to git.

Related: [ops-trai-dlt-sms-runbook.md](./ops-trai-dlt-sms-runbook.md) · [product-transactional-sms-guidelines.md](./product-transactional-sms-guidelines.md) · [subprocessors.md](./subprocessors.md)

---

## A. Before deploy — DLT portal (ops / compliance)

- [ ] Company registered as **Principal Entity** on the operator DLT portal (VIL / Airtel / Jio / BSNL as required by Fast2SMS)
- [ ] **PE ID** approved and copied  
  → will set `Fast2Sms:PrincipalEntityId`
- [ ] **Header / Sender ID** approved as **Transactional** (e.g. `SHPOTP`)  
  → will set `Fast2Sms:SenderId`
- [ ] Template approved — **Login OTP** (exact text below) → Message ID → `DltTemplates:LoginOtp`
- [ ] Template approved — **Pickup OTP** → Message ID → `DltTemplates:PickupOtp`
- [ ] Template approved — **Parcel ready / service alert** → Message ID → `DltTemplates:ParcelReady`
- [ ] PE + header + all three templates linked / whitelisted on the **Fast2SMS** account
- [ ] Production Fast2SMS **API key** issued (live key, not test)

### Registered template texts (must match code)

| Key | Exact registered text |
|-----|------------------------|
| Login OTP | `Smart Package Hub login OTP {#var#}. Valid {#var#} min. Do not share.` |
| Pickup OTP | `Smart Package Hub OTP {#var#} for AWB {#var#}. Valid {#var#}. Do not share.` |
| Parcel ready / service alert | `Smart Package Hub alert: {#var#}. Ref: {#var#}. Open the app for details.` |

---

## B. Production config values to set

Paste into Production secrets / `appsettings.Production.json` overlay / env vars (names as used by the API).

### B1. Fast2SMS / DLT (required for lawful SMS)

| Setting | Config key | Prod value | Your value |
|---------|------------|------------|------------|
| Enable SMS provider | `Fast2Sms:Enabled` | `true` | |
| Route | `Fast2Sms:Route` | `dlt` | |
| API key | `Fast2Sms:ApiKey` | _secret from Fast2SMS_ | |
| Base URL | `Fast2Sms:BaseUrl` | `https://www.fast2sms.com` (default OK) | |
| Principal Entity ID | `Fast2Sms:PrincipalEntityId` | _from DLT portal_ | |
| Sender / header | `Fast2Sms:SenderId` | _approved header, e.g. SHPOTP_ | |
| Login OTP template ID | `Fast2Sms:DltTemplates:LoginOtp` | _approved Message ID_ | |
| Pickup OTP template ID | `Fast2Sms:DltTemplates:PickupOtp` | _approved Message ID_ | |
| Parcel ready template ID | `Fast2Sms:DltTemplates:ParcelReady` | _approved Message ID_ | |
| Legacy single template | `Fast2Sms:DltMessageId` | leave empty if B1 templates filled | |
| Send rate | `Fast2Sms:MaxSendsPerSecond` | `1` (raise only if provider allows) | |

**Fail-closed:** if PE, SenderId, or any required template ID is empty while `Route=dlt` and SMS is enabled, the app **will not send** and will log `TRAI/DLT fail-closed`.

### B2. Feature flags & auth (required so OTPs actually go out)

| Setting | Config key | Prod value |
|---------|------------|------------|
| Send login OTP via SMS | `FeatureFlags:SmsOtp` | `true` |
| Fixed / test OTP | `Auth:FixedLoginOtp` | `""` (empty — never a fixed code in prod) |
| Login OTP TTL (minutes) | `Auth:LoginOtpTtlMinutes` | `10` (or agreed value; must match template var) |

### B3. SMS abuse protection

| Setting | Config key | Prod value |
|---------|------------|------------|
| India mobiles only | `SmsPumpingProtection:RestrictToIndia` | `true` |
| reCAPTCHA on OTP request | `SmsPumpingProtection:RecaptchaRequired` | `true` |
| reCAPTCHA secret | `SmsPumpingProtection:RecaptchaSecretKey` | _Google secret_ |
| Min score | `SmsPumpingProtection:RecaptchaMinScore` | `0.5` (or agreed) |
| Per-IP / per-phone limits | `MaxRequestsPerIp`, `IpWindowMinutes`, `MaxRequestsPerPhone`, `PhoneWindowMinutes` | keep defaults unless ops changes |

### B4. Outbound queue (pickup / parcel SMS)

| Setting | Config key | Prod value |
|---------|------------|------------|
| Redis connection | `RedisConnectionString:Redis` | _prod Redis_ |
| Queue list key | `OutboundMessageQueue:RedisListKey` | `sph:outbound-messages` (or env-specific) |
| Poll interval | `OutboundMessageQueue:DequeuePollMilliseconds` | `500` |

Confirm the **OutboundMessageWorker** host is running in Production.

### B5. WhatsApp fallback (optional)

| Setting | Config key | Prod value |
|---------|------------|------------|
| Enable fallback | `WhatsAppFallback:Enabled` | `true` only if BSP/gateway is ready; else `false` |
| Gateway URL | `WhatsAppFallback:WebhookUrl` | _BSP webhook_ or empty (log-only) |

If enabled, document the vendor in the DPA / [subprocessors.md](./subprocessors.md).

### B6. Related prod settings (SMS-adjacent)

| Setting | Config key | Prod note |
|---------|------------|-----------|
| CORS | `CorsOrigin` | `https://app.smartpackagehub.com` |
| Allowed hosts | `AllowedHosts` | prod domains only |
| DB | `DbContextSettings:ConnectionString` | prod Postgres secret |
| Parcel photos | `ParcelPhotoStorage:*` | GCS (or prod provider), not Local |
| Ops job alerts | `OpsJobAlerts:AlertEmail` / `AlertWebhookUrl` | set so DLT/job failures are visible |
| Swagger | `swagger:enabled` | `false` |
| Consent / policy URL | `ConsentNotice:PrivacyPolicyUrl` | live privacy policy URL |

---

## C. Example Production secret block (fill blanks)

```json
{
  "FeatureFlags": {
    "SmsOtp": true
  },
  "Auth": {
    "FixedLoginOtp": "",
    "LoginOtpTtlMinutes": 10
  },
  "Fast2Sms": {
    "Enabled": true,
    "ApiKey": "<FAST2SMS_LIVE_API_KEY>",
    "BaseUrl": "https://www.fast2sms.com",
    "Route": "dlt",
    "PrincipalEntityId": "<PE_ID_FROM_DLT_PORTAL>",
    "SenderId": "<APPROVED_HEADER>",
    "DltTemplates": {
      "LoginOtp": "<LOGIN_OTP_TEMPLATE_MESSAGE_ID>",
      "PickupOtp": "<PICKUP_OTP_TEMPLATE_MESSAGE_ID>",
      "ParcelReady": "<PARCEL_READY_TEMPLATE_MESSAGE_ID>"
    },
    "DltMessageId": "",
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
  "RedisConnectionString": {
    "Redis": "<PROD_REDIS>"
  }
}
```

---

## D. After deploy — smoke tests

- [ ] Login OTP to a real India mobile → SMS delivered; Seq has **no** `TRAI/DLT fail-closed`
- [ ] Pickup OTP (staff generate or resident request) → SMS delivered
- [ ] Parcel-ready / intake notice → SMS delivered (service-alert template)
- [ ] Intentionally wrong/missing template ID in a **non-prod** check → send blocked + Error log (proves fail-closed)
- [ ] Confirm message body has **no** offers / marketing
- [ ] If WhatsApp fallback enabled: force SMS failure once → fallback only, same transactional body

---

## E. Owners (fill names)

| Item | Owner | Done |
|------|-------|------|
| PE / header / template registration on DLT | Ops / compliance | [ ] |
| Fast2SMS account + API key | Ops + Eng | [ ] |
| Secrets in Production environment | Eng | [ ] |
| Smoke tests on live numbers | Ops + Eng | [ ] |
| Subprocessor / DPA update if WhatsApp on | Legal + Ops | [ ] |
