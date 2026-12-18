# Subprocessors & messaging providers

**Audience:** Legal, ops, engineering (DPA appendix / privacy disclosure)  
**Related checklist:** R3, ENG-DPDP-07  
**Privacy Policy:** linked from the resident app / `privacy-policy.html`

This list names processors that may handle personal data (phone numbers, message content, identifiers) when SPH sends service communications. Update when vendors change.

| Service | Purpose | Data typically shared | Region / notes |
|---------|---------|------------------------|----------------|
| **Fast2SMS** | Transactional SMS (TRAI/DLT templates: Login OTP, Pickup OTP, Parcel ready / service alert) | Mobile number, template variables (OTP, AWB, flat, etc.), PE/header metadata | India SMS route; see [ops-trai-dlt-sms-runbook.md](./ops-trai-dlt-sms-runbook.md) |
| **WhatsApp fallback gateway** | Optional fallback when SMS submit fails (`WhatsAppFallback:Enabled`) | Same transactional body + destination number; idempotency key | Configured via `WhatsAppFallback:WebhookUrl`. When the URL is empty, fallback is **logged only** (no third-party send). Not a promotional channel — same transactional copy only. |
| Cloud host / DB / object storage | App hosting, package photos, operational data | Per environment (see deploy docs) | Document concrete vendors in the signed DPA |
| Email provider (e.g. Zoho / ZeptoMail) | Ops / support email where enabled | Email addresses, ticket content | See `Email` config |
| Push notification infrastructure | In-app / device push where enabled | Device tokens, notification payload | Society / app config |

### WhatsApp fallback (explicit)

SPH may attempt **WhatsApp** delivery only as a **failover after SMS failure**, using the **same transactional message body** (no offers). Enablement and webhook endpoint are controlled by ops (`WhatsAppFallback`). Treat the configured WhatsApp Business / BSP gateway as a subprocessor in society DPAs when the webhook is live.
