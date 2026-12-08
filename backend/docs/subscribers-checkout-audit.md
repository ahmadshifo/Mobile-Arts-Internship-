# Subscribers and Checkout audit

This records the pre-integration behavior reviewed for Task 1. The retired frontend scripts and demo modules are available in frontend commit `7b57da6`.

## Checkpoint

Services and Operators already use ASP.NET Core and MySQL. Subscribers still use JSON Server and browser-side refund logic. Checkout still uses a fixed offer, a browser-only verification code, and a fixed receipt. The API contracts and column names below are drafts for the next tasks.

The backend working branch is `feature/backend` at `666e549` with existing local edits to `ServiceRequests.cs` and `Operator.cs`. The nested frontend working branch is `feature/services-flow` at `7b57da6`. The development database `mobibox_lite` currently contains `operators`, `services`, and `__efmigrationshistory`. The migration should preserve those records and any auth tables present in another target environment.

## Current data sources and actions

| Surface | Current operation and storage |
|---|---|
| Services list, search, operator filter, retry, totals | `GET /api/services?page=n` loads all pages. Redux filters `services.name` and `provider` by text and `operator_id` by ID. Summary counts all loaded non-deleted services and those with `status=Active`. Retry repeats the fetch. |
| Services row | Name, provider, USD price, cycle, trial days, subscriber count, and status come from `services.name`, `provider`, `price_usd`, `cycle`, `trial_days`, `subscriber_count`, and `status`. Operator name comes from `operators.name` via `services.operator_id`. The avatar initial and price/trial formatting are presentation. |
| Create, edit, read by ID, operator options | `POST /api/services`, `PUT /api/services/{id}`, `GET /api/services/{id}`, and `GET /api/operators`. The form also uses `category`, `description`, `keyword`, `shortcode`, `notification_url`, and `send_welcome_sms`. The API assigns `service_id`, `created_at`, and an initial count of zero. Success uses the returned ID, name, provider, status, operator, price, cycle, keyword, and shortcode. Preview/checklist, Discard, Clear filters, Back, and Create another use local UI state or navigation. |
| Service pause, activate, delete | `PATCH /api/services/{id}/status` changes `status`. `DELETE /api/services/{id}` returns 204 and sets `deleted_at`. List and detail hide soft-deleted rows. The list confirms deletion and the edit screen requires typing `DELETE`. The command remains reserved by the unique index on `(operator_id, keyword, shortcode)`. |
| Old Services mock | Before `7b57da6`, `npm.cmd run api` exposed JSON Server and the Services client used `GET/POST /services` and `GET/PUT/PATCH/DELETE /services/{id}`. The current mock server mounts only subscriber paths. `db.json.services` survives as a historical fixture and is used by the seed script. |
| Subscriber list and detail | `GET /subscribers` and `GET /subscribers/{id}` on port 3001 load `db.json.subscribers`. The list filters and paginates in Redux. Detail retry rereads the fixture. The detail uses the stored service name and any historical deletion flag. |
| Subscriber cancellation and refund | The frontend reads `GET /subscribers/{id}`, computes the cancellation and optional refund, and sends `PATCH /subscribers/{id}`. The mock prevents a second cancellation and rejects non-active rows or a missing reason. A generic subscriber PATCH handler also exists. There is no separate refund or SMS endpoint. |
| Checkout offer and entry | The sidebar opens `/checkout/mobile-number`. The layout hardcodes CloudPlay Games, marketing copy, one free day then $0.99/week, `STOP PLAY` to `1234`, and three carriers. Terms and Privacy are local dialogs. |
| Checkout phone and verification | The browser defaults to Lebanon/Cedar Mobile and lists Kuwait/Gulf Connect and UAE/Nova Telecom. It strips spaces, parentheses, and hyphens, accepts 7–9 digits, checks consent, and stores a masked number in `sessionStorage` with an in-memory fallback. **Send code** just navigates. **Confirm and subscribe** accepts `1234`, counts three wrong four-digit attempts, and locks locally. **Resend code** clears input and starts a 30-second browser timer. Refresh resets attempts and cooldown. |
| Checkout receipt and restart | `/checkout/subscribed` renders the fixture even on a direct visit. It shows CloudPlay Games, the masked phone or a default mask, 12 Nov 2026, $0.99/week, and `SUB-20261111-0912`. **Start playing** shows a message. **Run the demo again** clears the mask. Checkout makes no HTTP requests or billing/SMS calls. |

The active mock is `npm.cmd run api` → `scripts/mock-api.mjs` → `db.json`. Its URL preference is `NEXT_PUBLIC_MOCK_API_URL`, legacy `NEXT_PUBLIC_API_URL`, then `http://localhost:3001`. The real catalog uses `NEXT_PUBLIC_DOTNET_API_URL`. The `check-services-pagination.ts` fetch fixture and `check-service-validation.ts` samples are automated check data. The root source archives are copies of earlier code.

The Services implementation lives in the API controller, manager, and catalog configuration. The historical frontend used `scripts/mock-api.mjs` and `src/lib/checkout/demo.ts`. [Services controller](../src/MobiBoxLite.API/Controllers/ServicesController.cs) · [Service manager](../src/MobiBoxLite.Application/Services/ServiceManager.cs) · [Service configuration](../src/MobiBoxLite.Infrastructure/Persistence/Configurations/ServiceConfiguration.cs)

## Staff permissions and public sessions

| Operation | Observed enforcement | Draft requirement |
|---|---|---|
| Services and Operators admin read/write | `UseAuthorization()` is present. The repository has no authentication scheme, authorization policies, or protected controller attributes. The Next.js admin layout renders a sidebar and a static Administrator label. | Protect admin pages and Services/Operators endpoints. Require authenticated staff and the appropriate catalog read/write permissions. Preserve deployed staff policies if supplied. |
| Subscriber list/detail | Loopback fixture reads have no staff identity check. UI masking is present. | Require staff read permission. Return masked phones and only the billing history needed by staff. Keep list, search, and detail entirely behind the staff policy. |
| Unsubscribe/refund | UI allows cancellation for Active rows. The mock checks status and reason, with refund eligibility calculated in the browser. | Require staff cancellation permission. Check refund permission whenever a refund is requested. Authoritatively check enrollment, latest eligible charge, and cancellation state. Persist the staff actor and timestamp. |
| Checkout offer | Browser renders a static offer. | Allow an anonymous read of a public projection for an eligible active service. Return public terms and carrier choices without admin fields or notification URLs. |
| Checkout start, session state, resend, verify, receipt, reset | Browser state has no server-side ownership check. | Bind requests to an opaque checkout session credential held in an HttpOnly cookie. Store a digest with expiry and scope the cookie to checkout API paths. Look up receipt by the verified session. Require a trusted origin for cookie-based writes and applicable CSRF protection. Return the same not-found result for missing or foreign sessions. Use HTTPS outside loopback development and avoid caching session responses. |

For staff API requests, propose 401 for missing authentication and 403 for a signed-in principal without the required permission. Staff permissions and public checkout grants must be evaluated independently. The names and source of staff claims are still open because neither checked-out branch defines them. [Backend startup](../src/MobiBoxLite.API/Program.cs) · [Admin layout](../../frontend/src/app/(admin)/layout.tsx) · [Sidebar](../../frontend/src/components/layout/Sidebar.tsx).

## Enrollment identity and six-table model

| Table | Existing or proposed responsibilities |
|---|---|
| `operators` | Existing operator ID and display name. Draft country/dial metadata or development carrier configuration supplies a billing operator candidate. The server resolves or validates the billing carrier. |
| `services` | Existing catalog, including its catalog operator FK, price, cycle, trial, and public description. Draft offer projects eligible data and a terms version. A catalog operator is the service owner while a billing operator is the carrier used on one enrollment. |
| `subscribers` | Draft `subscriber_id`, normalized and verified `phone_e164` where known, and `masked_phone` for historical display. A verified subscriber can own multiple enrollments. Legacy masked records require source identity keys because their true identities are unknown. |
| `subscriptions` | Draft `subscription_id` for each enrollment row and all admin actions. Link `subscriber_id`, `service_id`, and independent `billing_operator_id`. Store public display `subscription_code`, status, activation/consent and channel, immutable accepted price/currency/cycle/trial terms, trial and renewal dates, cancellation and actor metadata, and any legacy opening balances and activity. |
| `charges` | Draft `charge_id`, `subscription_id`, carrier transaction reference, amount/currency, result, timestamp, failure reason, charge/refund kind, and refund linkage through `original_charge_id`. Keep import source transaction IDs distinct from live provider references. |
| `otp_challenges` | Draft checkout attempt and challenge lifecycle. Store session credential digest, candidate phone, service and billing operator, accepted offer snapshot, provider reference or protected OTP verifier, expiration, send and attempt counters, supersession, consumption, and verified subscription link. Keep plaintext OTP out of API responses and persisted records. |

The existing browser route `/subscribers/[id]` stays the same and its parameter becomes `subscriptionId`. The public receipt displays `subscriptionCode`. A second subscription for the same verified phone gets a new `subscriptionId` and a distinct enrollment history. The six business tables can hold the visible timeline by projecting stored challenge, subscription, and charge events and supplementing them with the five historical fixture events stored on their enrollment.

For implementation, add separate controllers, Application managers, request/response contracts, validators and projections, domain state transitions, and EF repositories/configurations. Follow the Services dependency injection and problem-details handling. Use server transactions for each local state transition, uniqueness constraints and idempotency for repeat requests, and development SMS, billing and notification adapters behind interfaces. Provider calls need their own idempotency references and persisted outcomes so an ambiguous timeout can be reconciled before reporting success.

## Screen fields and future operations

### Subscribers

| Visible field or action | Draft source or behavior |
|---|---|
| Phone number, detail heading and breadcrumb | `maskedPhoneNumber` from server masking of `subscribers.phone_e164` or stored `masked_phone`. Search matches normalized visible digits to retain current masked search. Full-number staff search requires a separate privacy decision. |
| Service, filter options, deletion marker | `subscriptions.service_id` joins `services.name` and `deleted_at`, with a historical name snapshot for imported rows. Include options from staff-visible enrollment history before filters so archived catalog entries can still be found. |
| Operator and country | `billingOperator` from `subscriptions.billing_operator_id` joining `operators` and carrier country metadata. Return `catalogOperator` separately through `services.operator_id`. Display billing carrier in the existing column. |
| Subscribed, channel, display Subscription ID | `subscriptions.subscribed_at`, `channel`, and `subscription_code`. Keep legacy date precision and any unknown values. **View** navigates using the numeric `subscriptionId`, which also identifies unsubscribe and refund targets. |
| Status badges and tabs | `subscriptions.status`. Map API `PendingOtp` to **Pending OTP**. Calculate each tab count after phone/service filters and before filtering by status. |
| Page controls, range, no data/empty filters, retry | `GET /api/subscriptions` returns `items`, `totalCount`, `page`, `pageSize`, `statusCounts`, `hasAnySubscriptions`, and `serviceOptions`. Preserve page size 8, stable ordering such as `subscription_id ASC`, and reset page on filter changes. Derive page count and visible range from total. **Clear filters** restores defaults. **Retry** repeats the read. |
| Total paid, successes, failures, days subscribed | Net USD is signed settled transactions plus the legacy opening balance. Successful payment attempts include a successful retry. Failed attempts contribute zero paid. Add only known legacy count baselines. Derive elapsed days from activation to cancellation or the current date, using the recorded date precision. Render unavailable legacy metrics as the existing dash. |
| Price, free trial, next renewal | Format accepted `subscriptions.price_usd` and `billing_cycle`. Derive trial state from `trial_ends_at` and server time. Display `next_renewal_at` or **No renewal** after cancellation. Legacy stale dates are historical context until renewal eligibility is confirmed. |
| Charge table date, transaction ID, amount, result | `charges.occurred_at`, provider or historic transaction reference, signed/display amount, and type/status/reason. Display a failed attempt's requested amount while excluding it from net paid. Missing history gets the existing empty state. |
| Activity title and time | Server projection from checkout, activation, payment, refund, and cancellation facts and retained legacy activity. Use known timestamps, and show **No activity available** for a genuinely empty timeline. |
| Unsubscribe, reason, optional refund | `GET /api/subscriptions/{id}` exposes `canUnsubscribe` and `refundableCharge` after permissions and billing state. Show current reasons **Customer request**, **Operator request**, **Suspected fraud**, and **Billing complaint**. The checkbox selects the latest eligible original charge ID and shows its amount. **Keep subscription** closes the dialog. **Unsubscribe** sends the reason and optional ID, then renders saved state, updates the status/renewal/charge history, and shows SMS outcome from the adapter. **Back to list** is navigation. |

The historical refund calculation lived in `src/lib/api/subscribers/cancellation.ts`. [Subscriber list](../../frontend/src/app/(admin)/subscribers/page.tsx) · [Detail](../../frontend/src/app/(admin)/subscribers/[id]/page.tsx) · [Filters](../../frontend/src/store/slices/subscriberFiltersSlice.ts) · [Unsubscribe dialog](../../frontend/src/components/subscribers/UnsubscribeDialog.tsx)

### Checkout

| Visible field or action | Draft source or behavior |
|---|---|
| Header service name, marketing headline, description, bullets, secure branding | Offer uses `services.name` and `description`. Keep visual branding and approved marketing copy in presentation or offer configuration. Use eligible-carrier public copy for payment claims and footer names. |
| Offer amount, free-trial badge, billing period, consent text | `GET /api/checkout/offers/{serviceId}` projects `price_usd`, `cycle`, and `trial_days`. Consent displays the same versioned offer and terms. **Terms** and **Privacy** open approved copy reflecting server-side phone processing. |
| Country calling code, mobile number, carrier label | Render `billingOptions` from the offer. **Send code** posts selected country and input, the accepted offer version and accepted terms. Normalize/validate server-side and use the development SMS adapter for delivery. Carrier inference from a country code is a development assumption. |
| Step indicator, masked phone, input length, validity, error and attempt text | Derive step from current session plus route. Use `maskedPhoneNumber`, `codeLength`, `attemptsRemaining`, and `expiresAt` from the API. Submit the entered string to verify, then render the saved session result. Preserve leading zeroes and avoid storing the entered code in browser storage. |
| Resend button, cooldown, lockout, Change number/Start again | API checks eligibility, rate limits, and resend budget, invalidates previous challenge, and returns fresh `resendAvailableAt`/expiry. Reload hydrates saved state via `GET /api/checkout/session`. Change number and restart invalidate the current checkout state and return to mobile entry. |
| Success text, receipt Service, Mobile number, Free trial ends, Then, Subscription ID | `GET /api/checkout/receipt` uses the verified session's linked enrollment. Return service label, mask, actual trial end, accepted price/currency/cycle, public subscription code, and welcome SMS status. Render zero-trial offers appropriately. |
| SMS cancellation text, Start playing, Restart, Back to admin | Project keyword/shortcode from eligible cancellation routing, based on the catalog command and carrier rules. Use an approved launch destination or the existing development action message. Restart clears only checkout session state. The admin link navigates to a protected page. |

Current behavior [Mobile number](../../frontend/src/app/checkout/mobile-number/page.tsx) · [Verify code](../../frontend/src/app/checkout/verify-code/page.tsx) · [Subscribed](../../frontend/src/app/checkout/subscribed/page.tsx) · [Terms and Privacy](../../frontend/src/components/checkout/CheckoutNote.tsx).

## Worked example and draft contracts

CloudPlay Games uses live service ID **1** and catalog operator **1, Cedar Mobile**. In this example the development adapter permits Kuwait and resolves **2, Gulf Connect** as the billing operator. Draft assumptions are a 24-hour trial from verification, no upfront charge during trial, and success from the development activation adapter. The phone and response IDs below are illustrative.

### Offer and verification

`GET /api/checkout/offers/1` with no body → **200**. For this draft development offer, the adapter enables all three carriers shown in the current checkout.

```json
{
  "serviceId": 1, "serviceName": "CloudPlay Games",
  "description": "Play console-quality games on your phone with no downloads.",
  "catalogOperator": { "id": 1, "name": "Cedar Mobile" },
  "billingOptions": [
    { "operatorId": 1, "name": "Cedar Mobile", "countryCode": "LB", "countryName": "Lebanon", "dialCode": "+961" },
    { "operatorId": 2, "name": "Gulf Connect", "countryCode": "KW", "countryName": "Kuwait", "dialCode": "+965" },
    { "operatorId": 3, "name": "Nova Telecom", "countryCode": "AE", "countryName": "UAE", "dialCode": "+971" }
  ],
  "price": 0.99, "currency": "USD", "cycle": "Weekly", "trialDays": 1,
  "offerVersion": "cloudplay-v1", "termsVersion": "2026-12",
  "cancellation": { "keyword": "STOP PLAY", "shortcode": "1234" }
}
```

`POST /api/checkout/start` with a client-generated idempotency key. The API normalizes the phone and stamps consent using its clock.

```json
{ "serviceId": 1, "countryCode": "KW", "nationalNumber": "55500918", "acceptedTerms": true, "offerVersion": "cloudplay-v1", "termsVersion": "2026-12" }
```

**201** with the checkout-scoped cookie and a pending challenge. `GET /api/checkout/session` returns the same shape with live state for this cookie. The OTP is available through the development SMS adapter.

```json
{ "status": "PendingOtp", "maskedPhoneNumber": "+965 55 ••• 918", "codeLength": 4, "attemptsRemaining": 3, "expiresAt": "2026-12-02T09:05:00Z", "resendAvailableAt": "2026-12-02T09:00:30Z" }
```

`POST /api/checkout/resend` with the cookie and body `{}` at 09:01 UTC → **200**, after invalidating the first code. Retry before the allowed time → **429** with `Retry-After`. Resend retains the session attempt budget.

```json
{ "status": "PendingOtp", "maskedPhoneNumber": "+965 55 ••• 918", "codeLength": 4, "attemptsRemaining": 3, "expiresAt": "2026-12-02T09:06:00Z", "resendAvailableAt": "2026-12-02T09:01:30Z" }
```

`POST /api/checkout/verify` with the cookie, idempotency key and e.g. `{"code":"4382"}` from the development SMS adapter → **200** at 09:02 UTC. The server consumes the challenge, finds or creates the verified phone identity, and creates or links the enrollment with the accepted snapshot. A replay of the successful verification returns the same receipt. Draft errors include 400 for malformed input, 422 with remaining attempts for a wrong code, 409 for locked/changing terms or a disallowed duplicate enrollment, 410 for expiry, and 503 or a recoverable pending state for provider failure. Use problem details with stable error codes.

```json
{ "status": "Subscribed", "receiptUrl": "/api/checkout/receipt" }
```

`GET /api/checkout/receipt` with the verified cookie → **200**. A deep link without a verified session shows the recoverable checkout entry state. `DELETE /api/checkout/session` with the cookie → **204** for restart/change number. It retires checkout access without cancelling an activated enrollment.

```json
{
  "subscriptionCode": "SUB-20261202-1001", "serviceName": "CloudPlay Games",
  "maskedPhoneNumber": "+965 55 ••• 918", "trialEndsAt": "2026-12-03T09:02:00Z",
  "price": 0.99, "currency": "USD", "cycle": "Weekly",
  "welcomeSmsStatus": "Captured",
  "cancellation": { "keyword": "STOP PLAY", "shortcode": "1234" }
}
```

### Admin list and detail

`GET /api/subscriptions?phone=918&serviceId=1&status=Active&page=1&pageSize=8` as staff, with no body → **200**. One row appears on 2 Dec during the free trial. Options stay available across pages.

```json
{
  "items": [{
    "subscriptionId": 1001, "maskedPhoneNumber": "+965 55 ••• 918",
    "service": { "id": 1, "name": "CloudPlay Games", "isDeleted": false },
    "catalogOperator": { "id": 1, "name": "Cedar Mobile" },
    "billingOperator": { "id": 2, "name": "Gulf Connect", "countryName": "Kuwait" },
    "subscribedAt": "2026-12-02T09:02:00Z", "totalPaid": 0.00, "currency": "USD", "status": "Active"
  }],
  "totalCount": 1, "page": 1, "pageSize": 8, "hasAnySubscriptions": true,
  "statusCounts": { "all": 1, "active": 1, "pendingOtp": 0, "failed": 0, "unsubscribed": 0 },
  "serviceOptions": [{ "id": 1, "name": "CloudPlay Games" }, { "id": 2, "name": "Reels Video" }, { "id": 3, "name": "Kids Learn" }, { "id": 4, "name": "FitDaily" }]
}
```

**View** opens `/subscribers/1001`. `GET /api/subscriptions/1001` as staff, with no body → **200**. On 3 Dec after the adapter confirms the first $0.99 charge, the detail shows the same service, phone, and receipt code. It now shows one successful charge and the next weekly renewal. During the trial it would show zero charges, an empty charge table, `refundableCharge: null`, and 3 Dec as first due.

```json
{
  "subscriptionId": 1001, "subscriberId": 501, "subscriptionCode": "SUB-20261202-1001",
  "maskedPhoneNumber": "+965 55 ••• 918", "status": "Active",
  "service": { "id": 1, "name": "CloudPlay Games", "isDeleted": false },
  "catalogOperator": { "id": 1, "name": "Cedar Mobile" },
  "billingOperator": { "id": 2, "name": "Gulf Connect", "countryName": "Kuwait" },
  "price": 0.99, "currency": "USD", "cycle": "Weekly", "channel": "Web checkout (OTP)",
  "subscribedAt": "2026-12-02T09:02:00Z", "trialEndsAt": "2026-12-03T09:02:00Z",
  "nextRenewalAt": "2026-12-10T09:02:00Z", "totalPaid": 0.99,
  "successfulCharges": 1, "failedCharges": 0, "daysSubscribed": 1,
  "charges": [
    { "chargeId": 2001, "transactionId": "DEV-TX-2001", "occurredAt": "2026-12-03T09:02:00Z", "amount": 0.99, "currency": "USD", "kind": "Payment", "result": "Charged" }
  ],
  "activity": [
    { "title": "First charge after trial", "occurredAt": "2026-12-03T09:02:00Z" },
    { "title": "OTP verified, subscription started", "occurredAt": "2026-12-02T09:02:00Z" },
    { "title": "Verification code requested", "occurredAt": "2026-12-02T09:00:00Z" }
  ],
  "canUnsubscribe": true, "refundableCharge": { "chargeId": 2001, "amount": 0.99, "currency": "USD" },
  "cancellation": null
}
```

### Unsubscribe with optional refund

`POST /api/subscriptions/1001/unsubscribe` with staff credentials and an idempotency key. The checkbox selects original paid charge `2001`. Use `null` for cancellation alone. The server calculates the amount, confirms that the charge belongs to enrollment 1001, and checks it is the current eligible unrefunded charge. It records the staff actor, stops future renewals, and requests the refund and confirmation notification from the adapters.

```json
{ "reason": "Customer request", "refundChargeId": 2001 }
```

**200** after confirmed cancellation and refund, returning the refreshed detail. The excerpt below shows the changed fields, including a new refund linked to the original charge. The original payment remains in history and the successful payment count stays at one. A repeat with the same idempotency key returns the same result. A stale or already-refunded charge can return 409. If an external refund is pending, the UI needs a pending state until status is known.

```json
{
  "subscriptionId": 1001, "status": "Unsubscribed", "totalPaid": 0.00,
  "nextRenewalAt": null, "canUnsubscribe": false, "refundableCharge": null,
  "cancellation": {
    "reason": "Customer request", "occurredAt": "2026-12-03T10:15:00Z",
    "confirmationSmsStatus": "Captured", "refundedAmount": 0.99,
    "refund": {
      "chargeId": 2002, "transactionId": "DEV-REF-2002", "originalChargeId": 2001,
      "occurredAt": "2026-12-03T10:15:00Z", "amount": -0.99, "currency": "USD",
      "kind": "Refund", "result": "Refunded"
    }
  }
}
```

Read-back includes charge 2002 and timeline entries for the cancellation and refund. An additional enrollment for subscriber 501 retains its own price, renewal, status, and charges.

## Fixture inventory and import crosswalk

`subscribers.seed.json` and `db.json.subscribers` contain the same 14 enrollment IDs and common fields. The seed script links missing `serviceId` values by exact mock service name and adds only missing IDs. Use committed `db.json` at `7b57da6` as the enriched starter source and the seed file to reconcile overlapping fields. The 14 rows contain **8 Active, 2 Pending OTP, 2 Failed, and 2 Unsubscribed**. All phones are masked, and there are no cancellation objects, refund rows, or OTP challenges to import. The fixed checkout receipt has no matching starter enrollment.

| Mock service and command | Live catalog match | Mock enrollment IDs |
|---|---|---|
| 1 CloudPlay Games, Cedar Mobile, `PLAY / 1234` | ID 1, operator 1 | 1, 5, 9, 13 |
| 2 Reels Video, Gulf Connect, `REELS / 2345` | ID 2, operator 2 | 2, 6, 10, 14 |
| 3 Kids Learn, Nova Telecom, `LEARN / 3456` | ID 3, operator 3 | 3, 7, 11 |
| 4 FitDaily, Cedar Mobile, `FIT / 4567` | ID 4, operator 1. It is paused in the fixture and active in local MySQL. Keep the target state. | 4, 8, 12 |
| 5 Headline Hub, Gulf Connect, `NEWS / 5678` | ID 5, operator 2 | None |
| 6 GameZone, Cedar Mobile, `GAMES / 6789` | No live match. Candidate insert with a generated service ID if restoring extra mock catalog entries is approved. | None |
| 7 FC 26, Cedar Mobile, `GAME / 2345` | No command match. Live ID 23 also says FC 26 and EA SPORTS, but uses `GAMES / 7810` and $5.00 instead of the mock $20.00. Resolve with the owner before creating or linking another record. | None |

Use the fixture catalog operator name to find `operators.operator_id`, then match the service on `(operator_id, keyword, shortcode)` and confirm name, provider, and deletion state. Do this independently of the enrollment carrier. Cedar Mobile maps to 1 for 5 enrollments, Gulf Connect to 2 for 5, and Nova Telecom to 3 for 4. Enrollments 5–12 have differing catalog and billing operators. An import must preserve both.

- Keep one legacy identity per source row unless verified full numbers are supplied. Never reconstruct hidden digits or join by a matching mask. Store legacy keys for a repeatable import and let MySQL assign target IDs.
- Only source enrollment 1 has billing details. Preserve its public subscription code `SUB-20260902-0481`, rate, channel, dates, and all five activity entries with their original precision. Leave unknown enrollment price, trial dates, and terms empty. The current catalog price cannot establish an accepted historical price. Several source enrollment dates predate catalog seed dates. Two Pending OTP rows have historical dates and no reusable challenge. Record them as historical states.
- Enrollment 1 has six $0.99 attempts. `TX-88412`, `TX-87230`, `TX-86105`, and `TX-83920` succeeded, `TX-85077` succeeded on retry, and `TX-85011` failed for low balance. Retain the given references without inferring retry parentage or treating the fixture as proof of a refundable provider settlement.
- The six rows explain **$4.95** of the declared **$9.90** for enrollment 1. Its snapshot reports 10 successes and one failure, so it needs a reviewed **$4.95 and five-success** opening balance. The other 13 enrollments have aggregate totals but no detail. Across all 14, the declared total is **$131.84**, including **$126.89** unsupported by itemized payments. Store the residual as historical opening balance. Leave unrecorded charge counts and activity unknown.
- Use unique source keys for enrollments and charge rows and a deterministic activity import. Preflight catalog matches and report zero/ambiguous/deleted matches and differences. Import in a transaction with row-count and balance reconciliation. A second run should report unchanged rows without altering the live catalog, fabricating legacy charges, queuing notifications or scheduling past-due billing.

The historical frontend fixture builder was `scripts/seed-subscribers.ts`. [Original catalog and subscriber fixture](../../frontend/db.json) · [Enrollment seed](../../frontend/subscribers.seed.json) · [EF catalog seed](../src/MobiBoxLite.Infrastructure/Persistence/CatalogSeed.cs)

## Decisions before implementation

| Decision | Evidence and suggested starting rule |
|---|---|
| Price, currency and cross-carrier offers | The catalog has a USD price and a single catalog operator. Eight fixture rows billed elsewhere. Confirm eligible carriers, any price/shortcode override, and how routing handles ported numbers. Snapshot what the customer accepted and use it for billing and receipt. Decide whether offer changes during an OTP attempt require renewed consent. |
| Trial and renewal rules | Decide 24-hour vs calendar-day boundary, repeat-trial eligibility, service/phone duplicate enrollment, zero-day first charge, cycle anchor and monthly end-of-month behavior, time zone, failure retries and grace periods. The draft schedules first billing at trial end and the next weekly payment seven days later. Keep old imports out of live billing until reviewed. |
| Service pause, deletion and existing enrollments | Draft public offers require active, non-deleted services. Preserve historical enrollments and their service references. Decide if pause/delete blocks verification already in flight and whether existing renewals continue or stop. |
| Refund eligibility and adapter result | Current mock allows refund of only the latest successful amount within the balance, on an Active row. Confirm time limit, full vs partial refund, repeated cancellation, unknown historical transactions, failed/pending refunds, staff approvals, and whether cancellation completes while the refund is pending. Never issue a live refund from a fixture reference. |
| Historical subscriber counts | Live seeded totals are 18,420 / 12,905 / 6,310 / 9,870 / 725 (**48,230**). Imported Active enrollments would be 2 / 2 / 2 / 2 / 0. Preserve current display initially. Confirm whether the old counts are lifetime, active opening balances, or display fixtures and whether known imported rows overlap before deriving or changing the Services count. |
| Checkout eligibility and session detail | Choose staff auth source and policies, OTP provider, code length, expiry and retry limits, pending/failed new checkout visibility, receipt session lifetime, and multi-tab behavior. Decide persistence and retention for normalized phones and legacy masks. Replace demo Terms and Privacy with approved disclosure. |
| Notifications, access, and external retries | Decide when to send welcome and unsubscribe SMS, where **Start playing** directs eligible subscribers, and when to publish provider notifications. The public SMS cancellation instructions need a confirmed carrier route or revised copy. Persist idempotency and outcome within the six-table scope and finish account reconciliation before reporting confirmed billing results. |

## Repeatable Workbench check

Connect to the same local instance as the API and run this read-only query. The checkpoint returns **service ID 1, catalog operator ID 1 / Cedar Mobile, $0.99, Weekly, 1 trial day, Active**. Compare the result to the public offer above. The example's Gulf Connect billing operator belongs to the proposed enrollment rather than this catalog row.

```sql
SELECT s.service_id, s.name, s.operator_id AS catalog_operator_id,
       o.name AS catalog_operator, s.price_usd, s.cycle, s.trial_days, s.status
FROM mobibox_lite.services AS s
JOIN mobibox_lite.operators AS o ON o.operator_id = s.operator_id
WHERE s.operator_id = 1 AND s.keyword = 'PLAY'
  AND s.shortcode = '1234' AND s.deleted_at IS NULL;
```
