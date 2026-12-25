# Product guidelines — transactional SMS (no promotional copy)

**Audience:** Product, content, engineering  
**Compliance:** TRAI / DLT transactional route; checklist **A2**  
**Ops detail:** [ops-trai-dlt-sms-runbook.md](./ops-trai-dlt-sms-runbook.md)

---

## Rule

All **resident SMS** (login OTP, pickup OTP, parcel-ready / service alerts) must use **registered transactional DLT templates** only.

**Forbidden** on these messages:

- Offers, discounts, coupons, “% off”, sale language  
- Upsells, cross-sells, or marketing CTAs (“buy now”, “click here”, “unsubscribe”)  
- Appending promo footers or campaign links to service SMS  
- Mixing promotional WhatsApp blasts into the SMS fail-over path  

**Allowed:** OTP codes, AWB / package refs, shelf / flat, validity windows, “open the app for details”, and other service facts required to complete the mailroom flow.

---

## How product changes SMS copy

1. Draft transactional wording only (no promo).  
2. Ops registers the exact text on the DLT portal and updates template IDs.  
3. Engineering updates `TransactionalSmsTemplates` to match — never ship copy that diverges from the registered template.  
4. Do not add promotional variants behind feature flags on the transactional sender.

Promotional communications (if ever required) need a **separate** promotional DLT registration, consent, and product surface — **not** the transactional SMS path.
