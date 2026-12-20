# Support SLA targets for society onboarding

**Audience:** society onboarding, platform ops, society admin  
**Last updated:** 20 December 2026

Every new resident support ticket receives a priority and due timestamps for first response and resolution. Residents see the ticket status and these SLA targets in the mobile app. The admin Support queue shows whether each item is on track or breached.

## Business clock

General support SLAs use business time in the society timezone (default `Asia/Kolkata`):

- Business days: Monday to Friday
- Business hours: 09:00–18:00
- One business day: 9 business hours
- Weekends do not count
- Public holidays are not excluded in this release

The clock starts when the ticket is submitted. If that moment is outside business hours, counting starts at the next business opening.

## Default priorities

Priority comes from the urgency the resident selects:

| Urgency | Priority | First response | Resolution |
|---------|----------|----------------|------------|
| High | P1 | 4 business hours | 1 business day |
| Normal | P2 | 1 business day | 3 business days |
| Low | P3 | 2 business days | 5 business days |

## Privacy and data-rights tickets

Privacy and data-rights tickets do not use only the general support SLA. They use the rights SLA from US-SPH-10:

- Acknowledge Access, Correction, or Erasure within **2 business days** (`DataRights:AcknowledgeBusinessDays`)
- Fulfil within **30 calendar days** (`DataRights:SlaDays`)
- Fulfilment time waiting for society erase approval is excluded
- If the resident already has an open rights request, the support ticket follows that request’s due time
- Completion records an outcome: export delivered, corrected, erased, or rejected with a reason

Data-rights requests appear on the admin Data rights queue and Support queue. The admin dashboard highlights overdue acknowledgement or fulfilment.

## What onboarding should tell the society

1. Residents can raise a support ticket in the app and will see priority, status, first-response target, and resolution target.
2. Society admin and platform admin work the Support queue and record first response and resolution.
3. A ticket is **breached** when first response or resolution is still open after its due time, or was completed after the due time.
4. Privacy and rights requests follow the rights SLA, not the P1/P2/P3 support targets.
