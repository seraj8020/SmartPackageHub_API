# Resident erasure and society approval

**Status:** Product decision — default rule for the SPH Data Processing Agreement (DPA)  
**Applies to:** Resident personal data processed by Smart Package Hub (SPH) for a housing society  
**Recorded:** 14 December 2026

## Decision

SPH acts on the society's documented instructions as processor. Erasure of a
resident's data while that resident is an active member of a live society
requires approval from that society before SPH proceeds. The society is the
data fiduciary for the society's resident data and remains responsible for
deciding whether the request can be approved, subject to applicable law.

Society approval is not required when any of the following applies:

1. The resident has already been removed from the society.
2. The society has been fully offboarded from SPH.
3. A legal or retention schedule requires an automated purge after the
   applicable retention period expires.

In those cases SPH may proceed under the DPA, resident confirmation, and
required administrator or system checks. Data subject to a continuing legal
retention duty is restricted from ordinary use and erased when that duty ends.

## Request handling requirements

- For an active resident of a live society, set the request to **Awaiting
  society approval** and notify the society admin.
- Pause the request SLA while waiting for the society's decision. Show the
  paused state and reason to the resident and in the admin view; resume the SLA
  when the society approves or rejects.
- Society admins can **Approve** or **Reject**. A rejection must include a
  reason that can be shared with the resident, except where law prohibits
  disclosure.
- Record an immutable audit event for every approval or rejection, including
  request ID, society ID, actor ID, decision, timestamp, and rejection reason
  when applicable.
- In cases that do not require approval, proceed after resident confirmation
  and required administrator or system checks. Disable resident access and
  retain data in SPH's current storage for 60 days before the automated purge.
- After an active resident's request is approved, disable the resident's
  credentials and existing sessions immediately. Start the 60-day retention
  period at approval; purge at its expiry.
- When a society is offboarded, block resident access, start the same 60-day
  period for its resident data, and purge at expiry without individual society
  approval.
- Do not treat lack of a response as approval. Escalate overdue requests under
  the DPA's rights-request handling process.

## Admin and resident copy

**Admin guidance:** “Approval is required only when the resident is an active
member of a live society. Requests for removed residents, fully offboarded
societies, and scheduled legal or retention purges do not need society
approval.”

**Resident status:** “Awaiting society approval. The response time target is
paused while your society reviews this request.”

The published wording is maintained in
[`../SmartPackageHub_UI/public/privacy-policy.html`](../../SmartPackageHub_UI/public/privacy-policy.html).

## Implementation status

The API accepts resident-confirmed erasure requests, applies the live
membership/offboarding approval rule, exposes a society-scoped admin queue,
records decisions and SLA pause timestamps, and audits request, decision,
retention-start, and completion events. Approval or an exempt request locks
resident access and begins a 60-day retention period in the current database
and storage setup. A background worker then anonymizes the resident profile
and linked package recipient fields and removes linked support requests.
Operational package history and audit records remain with resident identity
removed. Offboarding applies the same lock and retention period to residents
of that society. No separate hot/cold storage tiers are configured.
This record is not a substitute for a signed DPA or legal review.
