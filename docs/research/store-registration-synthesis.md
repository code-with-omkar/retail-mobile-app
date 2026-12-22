# Research Synthesis: Store Registration (Swiggy & Zomato benchmark)

**Method:** Desk research (secondary sources) | **Sources:** 2 platforms, ~35 third-party guides
**Date:** 2026-12-22

> Caveat: Almost all sources are third-party blogs/agencies, not Swiggy/Zomato official docs. Treat details as a
> checklist to validate against partner.swiggy.com and Zomato for Business. Not primary user research: no participant counts.

## Current state in our app (from code)

- `Store` has only: name, address, lat/long, service radius, phone, isActive, belongs to an `Organization`.
- Admin portal `stores.component.ts` is **read-only** (list of stores). There is **no create/register store flow**; stores come from seed data / admin API.
- Registration endpoints exist only for **customers** (`RegisterCustomerRequest`). Store staff go through an **approval request** workflow (`ApprovalRequestsController`), decided by admin.
- No business/KYC fields (owner, PAN, GST, licence, bank), no onboarding status, no field help/tooltips.

## Executive summary

Both platforms use **self-serve application -> document/KYC upload -> verification (sometimes field visit) -> approval -> partner app/dashboard access**. The owner starts it; ops/agents assist or verify. Compliance docs are the main friction, so the platforms front-load a checklist and let applicants save and resume. Our app currently lacks the whole owner-facing flow.

## Key themes

### 1. Self-serve first, assisted second
Swiggy: apply at partner portal, enter entity name/address, upload docs. Zomato: add new listing or *claim an existing one*, fill partner form; some sources say a Zomato agent visits, collects documents and photographs the premises.
**Implication:** Support both paths in one data model: store self-registers, or admin/field agent registers on the store's behalf.

### 2. Standard document set
Business PAN, owner ID/KYC, bank details (cancelled cheque), FSSAI (food-specific), GST (conditional, sources conflict), shop/trade licence, menu/catalogue with images.
**Implication:** Make documents configurable per store category; mark mandatory vs conditional, with the reason shown.

### 3. Verification and status
Review takes days (sources: ~2-10 business days, unconfirmed). Possible clarification request or premises inspection. Partner gets dashboard/app access only after approval.
**Implication:** Explicit status lifecycle with reasons and a visible timeline.

### 4. Fees/terms disclosure
Some sources mention registration fee/commission; sources disagree. **Implication:** Show commercial terms before submit if any.

## Insights -> Opportunities

| Insight | Opportunity | Impact | Effort |
|---|---|---|---|
| Owner-initiated onboarding is the norm | Public "Register your store" flow in admin portal / mobile | High | High |
| Agents collect docs on behalf | "Register on behalf" for admin with audit trail (`createdBy`, `onBehalfOf`) | High | Med |
| Docs cause drop-off | Per-field tooltips, example, accepted formats, why we need it | High | Low |
| Applicants wait with no feedback | Status tracker: Draft -> Submitted -> Under review -> Needs info -> Approved/Rejected | High | Med |
| Bank/ID data is sensitive | Mask, encrypt at rest, restrict by permission | High | Med |
| Multi-step forms get abandoned | Save draft, resume by phone/email OTP | Med | Med |

## Recommended design points for our app

### Flow
1. **Two entry points, one record:** (a) Owner self-registration, (b) Admin "Register store on behalf" (admin enters details, then owner confirms/claims via OTP/invite link).
2. **Stepper (5 steps):** Owner & contact -> Store details & location -> Business/KYC documents -> Bank/payout -> Review & submit.
3. **Verify contact early:** phone/email OTP before the long form; prevents junk and enables resume.
4. **Draft autosave** and resume; show % complete.
5. **Location:** map pin + address autofill, service radius with explanation; validate against delivery area.
6. **Status lifecycle:** Draft, Submitted, NeedsInfo, Approved, Rejected, Suspended; rejection reason mandatory; notify via existing Notifications module.
7. **Approval reuse:** extend the existing `ApprovalRequests` workflow to store registration (admin approves; auto-approve optional by rule).
8. **Registered-by tracking:** `RegisteredByUserId`, `RegistrationSource` (Self | Admin | Agent), audit log.
9. **Role scope:** new permissions e.g. `store.register`, `store.register.onbehalf`, `store.approve`; stores only see own application.

### Tooltips (every field)
Pattern: label + `(i)` icon (tap/focus on mobile, hover/focus on web) + inline helper text for critical fields. Must be keyboard and screen-reader accessible (`aria-describedby`), and localised (the app already has Marathi strings).

| Field | Tooltip content |
|---|---|
| Store name | Name customers will see in the app. Use your board/shop name. |
| Owner full name | As on your government ID; used for verification. |
| Phone | Customers and our team call this for orders; we will send an OTP. |
| Email | For approval updates and login. |
| Address / pin | Exact shop location; drives delivery radius and customer search. |
| Service radius (km) | How far you deliver. Start small; you can change it later. |
| PAN | 10 characters, e.g. ABCDE1234F. Needed for payouts and tax. |
| GST number | 15 characters. Required only if registered or turnover above threshold; skip otherwise. |
| FSSAI / licence | Required for food items. Upload clear photo/PDF, under 5 MB. |
| Shop/trade licence | Proof the shop operates legally in your area. |
| Bank account / IFSC | Where settlements are paid. Account holder name must match PAN/business. |
| Cancelled cheque | Name and account number must be visible. |
| Operating hours | When you accept orders; outside these, you appear closed. |
| Catalogue/menu | Add top items now; more can be added after approval. |

Add per-field: example value, accepted format, validation message that explains the fix (not just "invalid").

### Data model additions (3NF)
- `StoreRegistration` (Id, StoreId?, Status, Source, SubmittedAt, ReviewedBy, RejectionReason)
- `StoreOwner` / `BusinessProfile` (Pan, GstNumber?, LegalName, OwnerName)
- `StoreDocument` (Type, FileRef, Status, ExpiresAt?)
- `StoreBankAccount` (encrypted, masked on read)
- `DocumentRequirement` (per store category, IsMandatory, HelpText) -> drives tooltips and checklist from config.

### Security
Encrypt PAN/bank at rest; mask on display; signed short-lived URLs for documents; rate-limit OTP (reuse `AuthRateLimiting`); audit every on-behalf action; OWASP file-upload checks (type, size, AV scan).

## Recommendations
1. **High:** Build store registration (self + on-behalf) on a single `StoreRegistration` record with status lifecycle; reuse approvals.
2. **High:** Config-driven field help/tooltips (content in one place, localised).
3. **Medium:** Draft save/resume and OTP verification.
4. **Medium:** Document requirements per category; conditional GST/FSSAI.
5. **Lower:** Field-agent visit workflow; claim-existing-store.

## Open questions
- Which store categories do we serve (food needs FSSAI; grocery/retail may differ)?
- Do we charge fees/commission at registration?
- Who approves: platform admin only, or organization admin for their own stores?
- Is KYC legally required at our payout level, and which payment partner verifies it?
- Should owners need a separate login before approval?

## Methodology notes
Secondary desk research via web search, 2026-12-22; third-party blogs conflict on GST, FSSAI strictness, fees and timelines. No usability data or interviews. Validate with 5-8 store-owner interviews and a prototype test.

## Sources
- [Partner with Swiggy: A Complete Guide](https://blog.swiggy.com/food/complete-guide-to-partner-with-swiggy/)
- [How To Register With Swiggy Online (ClearTax)](https://cleartax.in/s/how-to-register-with-swiggy-online)
- [Swiggy restaurant partner registration 2026 (Agile Regulatory)](https://www.agileregulatory.com/blogs/swiggy-restaurant-partner-registration-process-in-2026)
- [Register on Swiggy (UrbanPiper)](https://urbanpiper.com/blog/how-to-register-your-restaurant-on-swiggy)
- [Zomato Registration Guide (Paytm)](https://business.paytm.com/blog/?p=9007)
- [Zomato registration (Petpooja)](https://blog.petpooja.com/growth-scaling/restaurant-zomato-registration/)
- [Register on Zomato in 6 steps (UrbanPiper)](https://www.urbanpiper.com/blog/register-your-restaurant-on-zomato-in-6-easy-steps)
- [Zomato partner registration (Agile Regulatory)](https://www.agileregulatory.com/blogs/how-to-apply-for-zomato-restaurant-partner-registration-in-2026-)
