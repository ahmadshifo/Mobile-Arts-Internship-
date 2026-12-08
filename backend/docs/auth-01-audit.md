# AUTH-01 staff authentication audit

## Evidence and scope

- Backend `feature/backend` at `666e549` and frontend `feature/services-flow` at `7b57da6`, both with existing local work. The route inventory uses the working tree and the running local apps. Frontend work follows the installed Next.js documentation. [Frontend repository instructions](../../frontend/AGENTS.md)
- Assignment sources reviewed locally are the ClickUp export `[Full stack] Authentication & Authorization_ JWT, roles, protected screens _ #z8uq9mndjg.html`, `MobiBox_AUTH_01_to_12_Audited_Codex_Prompts.md`, and the current shared brief. The audited brief adds restricted first login and explicitly keeps customer Checkout public. It also resolves the original UI wording about locked or disabled accounts in favor of general guidance and one generic login error. [Previous Subscribers and Checkout audit](subscribers-checkout-audit.md)
- This checkpoint covers evidence and proposed contracts. Auth, user management, role enforcement, and refresh integration are later checkpoints.

## Current API and data paths

All paths below were found in the current controller source and the live OpenAPI document. The API uses camelCase JSON, string enums, and the existing Problem Details handler for validation, business conflicts, missing records, billing outages, and checkout errors. Current JWT challenges and forbids have no explicit Problem Details formatting. [HTTP configuration](../src/MobiBoxLite.API/Configuration/ServiceHttpConfiguration.cs) · [Exception handler](../src/MobiBoxLite.API/Configuration/ServiceExceptionHandler.cs)

| Current endpoint | Current access | Current request and response |
|---|---|---|
| `GET /api/services` | Anonymous | `search`, `operatorId`, `status`, `page` default 1, `pageSize` default 20. **200** with `items,totalCount,page,pageSize`. Items include catalog identity, provider, operator, price, cycle, trial, subscriber count, and status. Validation **400**. |
| `GET /api/services/{id}` | Anonymous | **200** service detail including category, description, keyword, shortcode, notification URL, welcome SMS setting, and creation time. **404** for missing or soft-deleted service. |
| `POST /api/services` | Anonymous | Create DTO contains service fields and numeric `operatorId`. **201** saved detail and `Location`. **400** validation, **409** reserved operator command. |
| `PUT /api/services/{id}` | Anonymous | Same fields as create. **200** saved detail, **400**, **404**, **409**. |
| `PATCH /api/services/{id}/status` | Anonymous | `{"status":"Active"}` or `{"status":"Paused"}`. **200** saved detail, **400**, **404**. |
| `DELETE /api/services/{id}` | Anonymous | **204** soft delete, **404** missing or already deleted. Historical enrollments retain their reference. |
| `GET /api/operators` | Anonymous | **200** array of `{id,name}`, used by the Services forms and filter. |
| `GET /api/subscriptions` | Bearer with `subscriptions:read` | `phone`, `serviceId`, `status`, `page`, `pageSize` default 8. **200** with server-filtered items, `totalCount,page,pageSize,hasAnySubscriptions,statusCounts,serviceOptions`. Rows use enrollment IDs, masked numbers, catalog and billing operators, status and net paid. **400** validation. |
| `GET /api/subscriptions/{id}` | Bearer with `subscriptions:read` | **200** enrollment detail with terms, trial and renewal dates, charge/activity history, net paid, cancellation and permission-aware `canUnsubscribe` and `refundableCharge`. **404** unknown ID. |
| `POST /api/subscriptions/{id}/unsubscribe` | Bearer read and cancel claims, nonblank `sub`. Refund additionally requires the refund claim. | UUID `Idempotency-Key`, body `{"reason":"Customer request","refundChargeId":null}` or a positive original charge ID. **200** refreshed detail, **400** invalid key/body, **401/403**, **404**, **409** ineligible payment/state/request replay conflict, **503** billing adapter unavailable. |
| `GET /api/checkout/offers/{id}` | Public | **200** offer snapshot and billing carrier options. Issues checkout cookie as needed. **404** inactive/deleted/missing service. |
| `POST /api/checkout/start` | Public, customer session | UUID key, service, country, national number, consent and offer/terms versions. **201** pending verification. **400** invalid input, **404** offer unavailable, **409** stale terms or conflicting request, **429** cooldown, **503** delivery/busy. |
| `POST /api/checkout/resend` | Customer checkout cookie | JSON object. **200** pending verification with new deadline. **404** missing session/offer, **409** locked/send limit/stale offer, **429** cooldown with `Retry-After`, **503** delivery/busy. |
| `POST /api/checkout/verify` | Customer checkout cookie | UUID key and code string. **200** verification result. **400** malformed, **404** missing session/offer, **409** conflict or locked/consumed, **410** expired, **422** wrong code with remaining attempts, **503** unavailable/busy. |
| `GET /api/checkout/session` | Customer checkout cookie | **200** pending/locked verification state or subscribed marker. **404** missing session. |
| `GET /api/checkout/receipt` | Verified customer checkout cookie | **200** persisted receipt with service, mask, trial, agreed price/cycle and subscription code. **404** missing or unverified session. |
| `DELETE /api/checkout/session` | Public, scoped to the caller’s checkout cookie when present | **204** clears checkout access. A pending enrollment can become Failed. An activated enrollment and its ledger stay intact. |
| `GET /WeatherForecast` | Anonymous | Template endpoint returning sample data. The frontend has no caller. |
| `GET /openapi/v1.json`, `GET /scalar/v1` | Development-only, currently anonymous | **200** documentation. Scalar also maps its supporting UI routes in Development. |

Checkout also enforces origin and transport checks. The checkout error envelope adds a stable `code` and optional attempt count. Customer reads and OTP mutations use a protected `MobiBox.Checkout` cookie on `/api/checkout`, `HttpOnly`, `SameSite=Strict`, and a 24-hour lifetime. Its current loopback HTTP development exception is specific to Checkout. [Services controller](../src/MobiBoxLite.API/Controllers/ServicesController.cs) · [Operators controller](../src/MobiBoxLite.API/Controllers/OperatorsController.cs) · [Subscriptions controller](../src/MobiBoxLite.API/Controllers/SubscriptionsController.cs) · [Checkout controller](../src/MobiBoxLite.API/Controllers/CheckoutController.cs) · [Checkout DTOs](../src/MobiBoxLite.Application/Contracts/Checkout.cs) · [Subscription DTOs](../src/MobiBoxLite.Application/Contracts/SubscriptionResponses.cs)

**Unsubscribe and refund write inventory.** The dialog dispatches `unsubscribeSubscriber`, which sends the sole live HTTP write `POST /api/subscriptions/{id}/unsubscribe`. The controller checks the UUID and refund permission before `SubscriptionManager` calls `BillingManager`. A shared enrollment lock serializes cancellation and renewal. The manager validates state and replay identity, checks the latest eligible original payment for an optional refund, calls the adapter and appends the negative ledger row, clears renewal, and records the cancellation actor and reason. The repository saves the enrollment, ledger and catalog count in one transaction. There is no separate refund controller action, public checkout cancellation route, or generic subscriber PATCH in the active code. Checkout reset affects checkout access and pending state. Billing CLI/worker paths collect due payments and can mark Failed, while fixture seeding can import historical statuses. These are distinct from unsubscribe/refund writes. [Unsubscribe dialog](../../frontend/src/components/subscribers/UnsubscribeDialog.tsx) · [Subscriber client](../../frontend/src/lib/api/subscribers.ts) · [Billing manager](../src/MobiBoxLite.Application/Services/BillingManager.cs) · [Billing repository](../src/MobiBoxLite.Infrastructure/Repositories/BillingRepository.cs) · [Public session reset](../src/MobiBoxLite.Application/Services/CheckoutManager.cs)

**Middleware and gaps.** Startup maps OpenAPI and Scalar in Development. Request middleware runs exception handling, HTTPS redirection, routing, CORS, authentication, then authorization before dispatch to the mapped endpoints. `StaffAuthorization` registers JWT bearer and the three subscription permission claims. Services, Operators and the admin layout lack staff guards. The audit found no Auth/Users controllers, Identity user/role stores, refresh persistence, first-login claim, or Services actor fields. The frontend currently uses a pasted bearer token saved in the current tab’s sessionStorage and presents a static staff identity. The live app uses MySQL for the six business tables. Source and package scans found no active json-server wiring or port 3001 listener. `subscribers.seed.json` feeds explicit development seeding, `db.json` is the historical fixture, and the Services pagination script’s fetch stub is test-only. [API startup](../src/MobiBoxLite.API/Program.cs) · [Current staff policy](../src/MobiBoxLite.API/Configuration/StaffAuthorization.cs) · [Pasted token helper](../../frontend/src/lib/api/staffAccess.ts) · [Frontend fixture notes](../../frontend/README.md)

## Proposed permission matrix

“Eligible” here means a valid bearer token, an effective staff role, and completed first-password change. `401` applies to missing/invalid/expired bearer on authenticated routes. `403` applies to a valid bearer with insufficient role or first-login restrictions. Both use Problem Details. Endpoint validation and business errors still apply for allowed callers.

| Endpoint or capability | Signed out | First-login restricted | Admin | Editor | Viewer |
|---|---|---|---|---|---|
| `POST /api/auth/login` | Valid credentials → 200 | Public login. Credentials determine restricted state. | Same | Same | Same |
| `POST /api/auth/refresh` | Valid refresh cookie → 200. Missing/invalid cookie → 401. | Valid cookie → restricted session until password change. | Valid cookie → current role | Same | Same |
| `POST /api/auth/logout` | 401 | 204 | 204 | 204 | 204 |
| `GET /api/auth/me` | 401 | 200 safe self profile with restriction | 200 | 200 | 200 |
| `POST /api/auth/change-password` | 401 | 204 after valid self-change | 204 after valid self-change | Same | Same |
| `GET /api/services` and `GET /api/services/{id}` | 401 | 403 | 200 | 200 | 200 |
| `GET /api/operators` | 401 | 403 | 200 | 200 | 200 |
| `POST /api/services` | 401 | 403 | 201 | 201 | 403 |
| `PUT /api/services/{id}` | 401 | 403 | 200 | 200 | 403 |
| `PATCH /api/services/{id}/status` | 401 | 403 | 200 | 200 | 403 |
| `DELETE /api/services/{id}` | 401 | 403 | 204 | 403 | 403 |
| `GET /api/subscriptions` and `GET /api/subscriptions/{id}` | 401 | 403 | 200 | 200 | 200 |
| `POST /api/subscriptions/{id}/unsubscribe`, with or without an optional refund | 401 | 403 | 200 when business rules pass | 403 | 403 |
| `GET /api/users` | 401 | 403 | 200 | 403 | 403 |
| `POST /api/users` | 401 | 403 | 201 | 403 | 403 |
| `PUT /api/users/{id}/role` | 401 | 403 | 200 for permitted target. Self-demotion → 403. | 403 | 403 |
| `PATCH /api/users/{id}/status` | 401 | 403 | 200 for permitted target. Self-disable → 403. | 403 | 403 |
| All seven Checkout operations listed above | Customer session rules | Same | Same | Same | Same |
| Public staff registration | No route | No route | Use `POST /api/users` | No route | No route |

Use `CanViewServices` for Services and Operators reads, `CanEditServices` for create/edit/status, `CanDeleteServices` for soft delete, and `CanManageUsers` for Users. Subscribers needs equivalent read and Admin write policies. Apply the write rule both at the unsubscribe action and where its optional refund is accepted. Keep billing eligibility and authorization separate. Project the same eligibility into `canUnsubscribe` and `refundableCharge` so read-only roles can see history without action affordances.

Use an authenticated staff JWT fallback with the normal-work restriction. Apply the same restriction to every normal named policy, since explicit policies do not inherit the fallback. Use a separate authenticated self-service policy on `me`, change-password and logout. Within staff auth, login and refresh are explicit anonymous exceptions at the middleware level. Refresh authenticates the cookie in the action. Checkout retains its explicit anonymous boundary and independent cookie. Keep unmatched routes unregistered, including register/sign-up. A global fallback can challenge an anonymous request to an unmatched path before routing would return 404. Treat the sample WeatherForecast and dev docs as explicit nonbusiness decisions before implementation. Suggested behavior is remove the sample endpoint or let the staff fallback protect it, and protect the development docs with eligible Admin access. [ASP.NET Core policy selection](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/policies?view=aspnetcore-10.0)

**Audit actors.** Create stamps both `CreatedBy` and `UpdatedBy` from the stable staff ID exposed by `ICurrentUserService`. A persisted PUT, status transition, and soft delete stamp `UpdatedBy` and retain the original creator. An idempotent status request with no persisted change can preserve its audit fields. Checkout and billing subscriber-count updates are automated bookkeeping and preserve staff actor fields. Denied, validation-failed and conflicting requests should leave business data and actor fields intact. Preserve existing service responses and the create `Location` header. Review historical/seed actor nullability, actor ID type, and database migration details at AUTH-02. [Current service entity](../src/MobiBoxLite.Domain/Entities/Service.cs) · [Services manager](../src/MobiBoxLite.Application/Services/ServiceManager.cs) · [Automated catalog count](../src/MobiBoxLite.Infrastructure/Persistence/MobiBoxDbContext.cs)

The Application layer owns `IAuthService`, `ITokenService`, `ICurrentUserService`, auth DTOs and validators. Infrastructure implements Identity users, roles, MySQL stores, token generation and refresh storage. The API owns Auth/Users controllers, JWT configuration and policies. The request-scoped current user adapter reads the authenticated principal and exposes it through the Application interface. Domain stays independent of Identity.

## Assignment contract and proposed DTOs

The original export fixes the nine paths, access and success outcomes, and gives the login and `me` field lists. It does not give exact JSON request field names, full refresh/Users representations, or all action-specific errors. The examples below are proposed names and shapes for this checkpoint. `mustChangePassword` is the additive JSON indicator to carry everywhere the API returns a current staff user. `expiresAt` describes the access token in UTC. IDs can be opaque strings. Password and token placeholders are illustrative.

| Endpoint | Request | Success | Error contract |
|---|---|---|---|
| `POST /api/auth/login` | `LoginRequest {email,password}` | **200** `{accessToken,expiresAt,user}` and refresh cookie | **400** malformed request, **401** identical for unknown email, wrong password, locked, disabled. Exact detail `Invalid email or password.` **403** for rejected browser origin. |
| `POST /api/auth/refresh` | Refresh cookie, no JSON body | **200** same access envelope as login, replacement refresh cookie | **401** for missing, invalid, expired, revoked, consumed or disabled session. A losing rotation cannot overwrite or delete the winning response’s cookie. **403** for rejected browser origin. |
| `POST /api/auth/logout` | Bearer, optional matching refresh cookie, no JSON body | **204**, revoke current session and clear cookie. Repeating with no cookie returns **204** for a valid bearer. | **401** missing/invalid bearer. **403** for rejected browser origin. |
| `GET /api/auth/me` | Bearer | **200** `{id,email,fullName,role,mustChangePassword}` | **401** missing/invalid/expired bearer. Restricted users can read only their own safe profile here. |
| `POST /api/auth/change-password` | Bearer, `ChangePasswordRequest {currentPassword,newPassword}` | **204**, clear restriction after a successful change, revoke the user’s refresh sessions and clear the cookie | **400** invalid body/current password/new policy. **401** missing/invalid bearer. **403** for rejected browser origin where cookie clearing is involved. The UI confirms the new password locally. |
| `GET /api/users` | Eligible Admin bearer | **200** array of `StaffUser` | **401**, **403** |
| `POST /api/users` | `CreateUserRequest {email,fullName,initialPassword,role}` | **201** safe `StaffUser` with `mustChangePassword:true` | **400** validation or unsupported role, **401**, **403**, **409** duplicate normalized email |
| `PUT /api/users/{id}/role` | `UpdateUserRoleRequest {role}` | **200** updated safe `StaffUser` | **400** invalid role, **401**, **403** role denial or self-demotion, **404** unknown target |
| `PATCH /api/users/{id}/status` | `UpdateUserStatusRequest {isEnabled}` | **200** updated safe `StaffUser` | **400** missing/malformed boolean, **401**, **403** role denial or self-disable, **404** unknown target |

Example login/refresh success and matching `me` projection:

```json
{
  "accessToken": "<access-jwt>",
  "expiresAt": "2026-12-06T10:15:00Z",
  "user": {
    "id": "staff-example",
    "email": "reviewer@example.test",
    "fullName": "Test Reviewer",
    "role": "Editor",
    "mustChangePassword": true
  }
}
```

`me` returns the object inside `user` directly. For login credential failures use Problem Details with the same `status:401`, `title:"Unauthorized"` and `detail:"Invalid email or password."` for all four account states. Keep account-specific reasons in internal diagnostics. Browser guidance can say accounts lock for 15 minutes after five failed passwords and staff should contact an Admin for access issues. It should make no inference about the submitted email.

Example Admin create request and safe `StaffUser` response:

```json
{
  "email": "reviewer@example.test",
  "fullName": "Test Reviewer",
  "initialPassword": "<temporary-password>",
  "role": "Editor"
}
```

```json
{
  "id": "staff-example",
  "email": "reviewer@example.test",
  "fullName": "Test Reviewer",
  "role": "Editor",
  "isEnabled": true,
  "mustChangePassword": true,
  "lastLoginAt": null
}
```

A password-change request is `{"currentPassword":"<current-password>","newPassword":"<new-password>"}`. Role and status requests are `{"role":"Viewer"}` and `{"isEnabled":false}`. Use one effective role from `Admin`, `Editor`, `Viewer`. Validate email and normalized uniqueness on create, required name, required initial password, and the assigned role. Enforce minimum eight characters, uppercase, lowercase and a number without adding an unapproved symbol rule. Restrict credential and token output to the access JWT response and the opaque refresh cookie. Never echo an initial password.

## Account and session lifecycle

| Event | Server state and browser behavior |
|---|---|
| Configured first Admin | Bootstrap once with development secrets or deployment configuration and retain existing credentials on restart. The bootstrap identity follows the separate bootstrap flow described in AUTH-03. |
| Admin creates any staff role | Store Identity password hash, assign exactly one role and set `MustChangePassword=true`. Keep the initial password out of responses and browser state after submission. |
| First successful sign-in | Issue 15-minute access JWT with effective role and restriction, record last login and issue refresh cookie. UI routes to change-password, preserving any safe return destination. Only self profile, password change and sign-out are open to the restricted bearer. Refresh can rehydrate that same limited session. |
| Password change | Verify the caller’s current password, enforce the new password policy, clear the restriction only on success and revoke existing refresh sessions. Clear cookie and client state. Require fresh login with the new password. The old restricted access JWT stays restricted through its remaining lifetime. |
| Admin changes someone’s role | Atomically replace the role. Already-issued access JWTs retain their permission snapshot until expiry. Refresh issues the current role. `me.role` and the frontend action guards should describe the effective JWT; the Users list describes stored staff roles. |
| Admin disables account | Reject disabled login via the generic response and revoke refresh sessions atomically with disable. Re-enabling does not restore revoked sessions. A previously issued access JWT retains its existing permissions until expiry. |
| Refresh | Match opaque-cookie digest and reject expiry, revocation and reuse. Consume predecessor and create successor atomically. Use current enabled status, current role and current first-login state. Keep failed/replayed responses from changing the replacement cookie. |
| Logout | Require the signed-in staff identity, revoke the matching refresh session and clear the cookie with matching path and attributes. Include the case where rotation completes just before logout so the successor cannot restore the session. Keep separate staff sessions independent. Clear Redux memory and stale request results. Reload/Back should require a new sign-in. |

**Proposed lifetime and cookie.** Each refresh token expires seven 24-hour days after its own UTC issuance. Rotation starts a new seven-day window for the successor. The assignment does not specify an absolute family cap. MySQL expiry is authoritative, and browser expiry should match. Use a host-only `MobiBox.StaffRefresh` cookie on `/api/auth` with `Secure`, `HttpOnly` and `SameSite=Strict` for same-site deployments. The path covers refresh, logout and password change. Require an explicitly allowed `Origin` on login and cookie-backed mutations as a CSRF check. Include that header in direct development requests. Keep CORS before authentication/authorization, use `credentials: "include"` on the trusted staff API, and allow required headers including `Authorization`, `Content-Type` and unsubscribe’s `Idempotency-Key`. Retain credentialed access for `http://localhost:3000` and the current `http://localhost:3002` workflow. [ASP.NET Core CORS](https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-10.0) · [Fetch credentials](https://developer.mozilla.org/en-US/docs/Web/API/Request/credentials) · [RFC cookie semantics](https://httpwg.org/http-extensions/draft-ietf-httpbis-rfc6265bis.html)

**Local transport decision.** The live frontend is `http://localhost:3002` and its API base is `http://localhost:5284/api`. Port 3000 is part of the CORS allowlist even when no frontend is listening on it. The HTTPS launch profile advertises `https://localhost:7264`, but the port did not answer and `dotnet dev-certs https --check` found no valid certificate. For AUTH-05 validate the browser’s loopback handling with both apps on HTTP localhost and the staff cookie still marked Secure. Also document a trusted HTTPS pair using localhost for both apps and an explicit HTTPS frontend origin. Mixing HTTP frontend with HTTPS API changes the schemeful site, so credentialed CORS by itself cannot make a Strict cookie send. Keep the customer cookie and Checkout origin policy separate. [Local API profiles](../src/MobiBoxLite.API/Properties/launchSettings.json) · [Development origins](../src/MobiBoxLite.API/appsettings.Development.json) · [Secure cookie and localhost behavior](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Set-Cookie)

## Frontend integration map

| Area | Current behavior and later integration |
|---|---|
| `/`, `(admin)/layout.tsx`, sidebar | Root redirects to `/services`, and admin layout renders immediately. Gate the admin group while refresh bootstraps so protected content cannot flash. Replace the sidebar placeholder identity with the authenticated name and role, and add **Change password** and **Log out**. Admin alone sees Users. |
| `/services`, `/services/new`, `/services/[id]/edit` | Existing `servicesSlice`, operator fetches, selectors and filters stay as the data and Redux baseline. Move their HTTP calls to the shared staff transport. Admin/Editor see Create, Edit and StatusSwitch. Admin alone sees Delete on both list and edit. Guard direct new/edit URLs as well as the buttons. Preserve existing request/error/modal UX and API shape. |
| `/subscribers`, `/subscribers/[id]` | Existing `subscribersSlice` drives paged list/detail and unsubscribe through the three real .NET routes above. A shared bearer transport replaces the pasted-token UI. All eligible staff can read, while only Admin gets cancellation actions. The refund option also depends on server eligibility. Preserve the UUID on retry and server amounts, history, masked numbers and soft-delete history. |
| `/checkout/mobile-number`, `/checkout/verify-code`, `/checkout/subscribed` | Existing shared Checkout frame and separate credentialed client stay outside the admin route gate and the staff 401 refresh handler. The customer cookie owns verification and receipt. The Back to admin link can enter the protected Services route. |
| `/login`, `/forbidden`, proposed `/change-password`, `/users` | Add login and required/regular password-change UI with Zod, loading/error states and the existing components. Use an internal, authorized return URL and fall back to Services. Fully signed-in `/login` goes to Services, restricted users go to password change and can log out. Protected direct navigation with a wrong role goes to `/forbidden`. Users owns list/create/role/status state and hides self-demotion and self-disable. |
| Shared client and Redux | Add `authSlice` with user, in-memory access token, status/error and `login`, `refreshSession`, `logout`, `fetchMe` thunks. Use one staff fetch wrapper on the trusted API origin with bearer and credentials. Share one refresh across eligible 401s, replay each once, and skip recursive refresh for auth lifecycle calls. Treat 403 as permission failure. Cancel or discard stale responses on logout. Add `usersSlice` for staff administration. Use a shared `Can` or `usePermission` guard consistent with the backend. |

Subscribers API dependency is present for list, detail and combined unsubscribe/refund. The dependency is migrating those existing claim-based routes and the browser transport to the same role/first-login policy. There is no missing standalone refund endpoint to implement. API role coverage remains unverified until the new policy exists and is exercised directly for each role. [Admin layout](../../frontend/src/app/(admin)/layout.tsx) · [Services Redux](../../frontend/src/store/slices/servicesSlice.ts) · [Subscribers Redux](../../frontend/src/store/subscribersSlice.ts) · [Checkout frame](../../frontend/src/components/checkout/CheckoutFrame.tsx)

## Baseline verification and follow-up

| Read-only check | Expected from inspected baseline | Actual |
|---|---|---|
| `git status`, route and source scan | Dirty working trees and existing customer/public and staff-claim routes | Both branches have local changes. Live OpenAPI matches the business paths above. Auth/Users routes absent. No active json-server references. |
| Anonymous catalog and diagnostics | Services and Operators open, dev docs and template open | Catalog and operators **200**, WeatherForecast **200**, OpenAPI and Scalar **200**. |
| Anonymous staff enrollment and proposed auth | Current bearer claim gates reject reads and unsubscribe. New auth routes absent. | List/detail and bodyless unsubscribe **401**. `/api/users` and `/api/auth/me` **404**. |
| Checkout without a cookie | Offer loads, session and receipt need customer access | Offer **200** with redacted checkout cookie attributes, session and receipt **404**. |
| Preflight from both HTTP origins | Exact `Access-Control-Allow-Origin`; Checkout alone enables credentials at baseline | **204** from both policies for ports 3000 and 3002. Only Checkout included `Access-Control-Allow-Credentials:true`. |
| Frontend routes | Existing admin shells and checkout load on the frontend. Staff screens pending. | `/services`, `/subscribers` and checkout entry **200** on 3002. `/login` and `/users` **404**. |
| Local app and MySQL configuration | HTTP frontend/API, six business tables plus EF metadata | API answered 5284 HTTP. No HTTPS 7264 response or valid dev certificate. Read-only `SHOW TABLES` showed `operators,services,subscribers,subscriptions,charges,otp_challenges` plus EF metadata and four business migrations. |

Commands used were repository reads and `rg`, `git status`, `curl.exe` and `Invoke-RestMethod` against the running APIs, `netstat`, `dotnet dev-certs https --check`, and read-only MySQL schema queries. No business or migration writes were performed. Login, refresh, Identity lockout, role/API denials, staff cookies in a real browser, and audit columns are unrun because they belong to later implementation tasks. HTTPS is currently unavailable in the local setup.

Remaining review decisions:

1. Approve the proposed request fields, `mustChangePassword` indicator, Users projection and error details. The assignment’s original success fields and status codes stay part of the contract.
2. Approve rolling seven-day refresh expiry, `/api/auth`, Strict, origin validation and the local browser topology. An absolute session cap and cookie-backed behavior across different production sites would require an additional decision.
3. Confirm the bootstrap Admin handling and historical Services audit actor representation at schema review. Confirm whether a status no-op updates the actor or keeps the original audit entry.
4. Confirm which development documentation routes should remain available under the protected fallback and whether to retire the unused WeatherForecast endpoint.
5. Confirm how to handle a stale effective Admin token attempting to restore its own Admin role or re-enable itself after another Admin changed it. The approved two self-restrictions apply immediately to requests to self-disable or self-demote. Existing access tokens otherwise retain their permission snapshot by requirement.

Short Windows reproduction with the current apps running:

```powershell
curl.exe -i "http://localhost:5284/api/services?pageSize=1"
curl.exe -i "http://localhost:5284/api/subscriptions"
curl.exe -i "http://localhost:5284/api/checkout/receipt"
curl.exe -i -X OPTIONS "http://localhost:5284/api/checkout/verify" -H "Origin: http://localhost:3000" -H "Access-Control-Request-Method: POST" -H "Access-Control-Request-Headers: content-type"
dotnet dev-certs https --check
```

Expect **200**, **401**, **404**, then **204** with the exact origin and credentials header. The certificate check supplies the current HTTPS baseline. In Workbench, `SHOW TABLES FROM mobibox_lite;` lists the business tables and EF metadata.
