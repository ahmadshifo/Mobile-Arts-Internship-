# AUTH-12 acceptance

The checks use the current backend and frontend working trees. Write checks create and remove disposable schemas on the configured local MySQL server. Browser writes use the normal Next.js routes and the real .NET API. The Users empty view uses one browser-only read fixture because an active Admin normally makes that list non-empty.

## Missing token and the Checkout boundary

Every 401 and 403 in the direct route checks validates `application/problem+json` and the matching status in the response body. For protected routes, 401 also includes a Bearer challenge.

| Case | Expected | Result and evidence |
|---|---|---|
| `GET /api/services` | 401 | **Pass** · AUTH06 |
| `GET /api/services/{id}` | 401 | **Pass** · AUTH06 |
| `POST /api/services` | 401 | **Pass** · AUTH06 |
| `PUT /api/services/{id}` | 401 | **Pass** · AUTH06 |
| `PATCH /api/services/{id}/status` | 401 | **Pass** · AUTH06 |
| `DELETE /api/services/{id}` | 401 | **Pass** · AUTH06 |
| `GET /api/operators` | 401 | **Pass** · AUTH06 |
| `GET /api/users` | 401 | **Pass** · AUTH07 and the .http script |
| `POST /api/users` | 401 | **Pass** · AUTH07 |
| `PUT /api/users/{id}/role` | 401 | **Pass** · AUTH07 |
| `PATCH /api/users/{id}/status` | 401 | **Pass** · AUTH07 |
| `GET /api/subscriptions` | 401 | **Pass** · AUTH06 |
| `GET /api/subscriptions/{id}` | 401 | **Pass** · AUTH06 |
| `POST /api/subscriptions/{id}/unsubscribe` | 401 with and without a refund | **Pass** · AUTH06 |
| `GET /api/checkout/offers/{serviceId}` | 200, customer cookie without a staff token | **Pass** · AUTH06 |
| `POST /api/checkout/start` | 201, pending enrollment with the customer cookie | **Pass** · AUTH06 |
| `GET /api/checkout/session` | 200, pending state for the customer cookie | **Pass** · AUTH06 |
| `POST /api/checkout/resend` | 429 during cooldown, 200 afterward | **Pass** · AUTH06 |
| `POST /api/checkout/verify` | 200, settled enrollment and matching receipt | **Pass** · AUTH06 |
| `GET /api/checkout/receipt` | 404 before verification and in the staff-only session, 200 in the verified customer session | **Pass** · AUTH06 |
| `DELETE /api/checkout/session` | 204, reset session loses receipt access and another checkout retains it | **Pass** · AUTH06 |
| Customer cookie used to read a staff service | 401 | **Pass** · AUTH06 |

## API role matrix

Use named staff accounts with the first-login restriction cleared. All rows passed in AUTH06 or AUTH07 against MySQL.

| Operation | Admin | Editor | Viewer | Evidence |
|---|---|---|---|---|
| Read Services list, by ID and Operators | 200 | 200 | 200 | AUTH06 |
| Create a valid Service | 201 | 201 | 403 | AUTH06 and its BE09 regression |
| Edit a Service | 200 | 200 | 403 | AUTH06 |
| Activate or pause a Service | 200 | 200 | 403 | AUTH06 |
| Soft-delete a Service | 204 | 403 | 403 | AUTH06 |
| Read Subscribers list and detail | 200 | 200 | 200 | AUTH06 checks eligibility fields per role |
| Unsubscribe without a refund | 200 | 403 | 403 | AUTH06 checks actor, count and paid amount |
| Unsubscribe with an eligible refund | 200 | 403 | 403 | AUTH06 checks the linked negative ledger entry and net paid |
| List or create staff | 200 or 201 | 403 | 403 | AUTH07 |
| Replace another account's role | 200 | 403 | 403 | AUTH07 |
| Change another account's enabled status | 200 | 403 | 403 | AUTH07 |
| Read an unknown subscription ID as Viewer | — | — | 404 | AUTH06 |
| Remove your own Admin role | 403 | — | — | AUTH07 checks unchanged role, status, stamp and refresh records |
| Disable your own Admin account | 403 | — | — | AUTH07 checks unchanged role, status, stamp and refresh records |

| Additional case | Result and evidence |
|---|---|
| Required first-login restriction on every normal staff route | **Pass** · AUTH06 ran all three restricted roles. Authenticated self-service allowed profile, password change and logout. Restricted refresh kept the restriction. |
| Services attribution on create | **Pass** · AUTH06 matched both actor columns to the creating Editor's ID in MySQL. |
| Services attribution on update | **Pass** · AUTH06 kept the creator and matched the updater to the acting Admin or Editor. |
| Services attribution on status change | **Pass** · AUTH06 matched the updater to the actor and preserved the creator, including the null creator of a legacy service. |
| Denied mutations | **Pass** · AUTH06 took MySQL snapshots of catalog, enrollment and charge rows around each caller's denied writes. Business values and audit fields matched. AUTH07 separately checked unchanged staff and refresh state after both self-denials. |
| Enrollment after related service is soft-deleted | **Pass** · AUTH06 kept the enrollment visible and returned the deleted catalog marker. |

## Browser role and session cases

The combined browser suite uses the project named `AUTH08`. Its stages also cover AUTH09 through AUTH11.

| Case | Result and evidence |
|---|---|
| Viewer Services | **Pass** · List and status text appeared. Create, Edit, status switch and Delete were absent. Direct create and edit URLs opened `/forbidden`. |
| Editor Services | **Pass** · Create, edit and status controls appeared on normal routes. Delete was absent. A real edit and status change succeeded. |
| Admin Services | **Pass** · All controls appeared. Confirmed delete returned 204 and MySQL recorded the actor. |
| Viewer Subscribers | **Pass** · List, service filter and paid detail worked. Unsubscribe and refund controls were absent. |
| Editor Subscribers | **Pass** · List and paid detail worked. Unsubscribe and refund controls were absent. |
| Admin Subscribers | **Pass** · Active paid enrollment was cancelled and a linked refund appeared immediately. The historical charge had no refund control. MySQL persisted the actor and one refund. |
| Admin Users navigation | **Pass** · The sidebar link appeared. Signed-out direct navigation redirected to login and Admin sign-in returned to Users. |
| Editor and Viewer Users navigation | **Pass** · The sidebar link was absent and direct navigation opened `/forbidden` for both roles. |
| Admin self-actions in Users | **Pass** · The current Admin's row displayed **Your account** and had no management actions. |
| Users management | **Pass** · The browser created an Editor, displayed duplicate-email feedback and last login, then persisted role and enabled-status changes through reload. The disabled account received the generic login failure. |
| Stale service write | **Pass** · After refresh changed Editor to Viewer, the request received 403, showed a permission error and kept the saved status. |
| Silent renewal and concurrent 401s | **Pass** · Protected content stayed hidden during a reload. On expiry, two requests returned 401, shared one refresh and each returned 200 on its only retry. |
| Browser logout | **Pass** · API logout cleared the cookie. Back and reload remained signed out. A separate interrupted logout check stayed signed out locally. |
| Generic login help | **Pass** · Invalid credentials displayed `Invalid email or password.` The same lockout and disabled-account guidance remained visible before and after failure. |
| Required first-login password change | **Pass** · Reload resumed the restricted screen. A wrong current password returned 400. A successful change returned 204, cleared the session, rejected the old password and preserved the authorized return destination for fresh login. |
| Regular password change | **Pass** · The account menu opened the regular form. A successful change cleared the cookie and required a fresh login with the new password. |
| Browser token storage | **Pass** · After login and after cookie-based reload, both `localStorage` and `sessionStorage` were checked for the current access and refresh values. Neither contained them. |
| Phone-width browser layout | **Pass** · Edge checked Services, login, password change, Checkout and Users at 390 px. Keyboard password visibility, menu navigation, confirmations and focus return passed. |
| Public Checkout and staff refresh in the browser | **Pass** · Checkout loaded a real offer with its own customer flow at desktop and phone widths. It made no staff refresh request. |
| Physical phone | **Unrun** · Edge at phone width was used for the responsive checks. |

## Access tokens, refresh tokens and lockout

| Case | Result and evidence |
|---|---|
| 15-minute access JWT | **Pass** · AUTH04 asserted `exp - iat = 15 minutes`, validated signature, issuer, audience and zero clock skew. AUTH05 observed the validator reject a previously issued JWT as it passed the boundary. |
| Seven-day refresh lifetime | **Pass** · AUTH05 controlled the clock and checked the exact expiry boundary and a new seven-day window after rotation. |
| Single-use rotation and replay | **Pass** · AUTH05 observed 200 and 401 on simultaneous uses, one successor in MySQL, and absent cookie changes from the losing response. Replay was rejected. |
| Cookie and CSRF | **Pass** · AUTH05 verified Secure, HttpOnly, host-only, SameSite Strict, `/api/auth`, exact credentialed localhost origin, rejected foreign origin, and no raw refresh value in JSON. |
| Server-side logout | **Pass** · AUTH05 checked revocation of the server-side credential, rejection after logout, the rotation/logout race and isolation of another device. |
| Role change on refresh | **Pass** · AUTH05 and AUTH07 checked the new role on refresh and the old role on an existing JWT. |
| Disable blocks sign-in and renewal | **Pass** · AUTH05 and AUTH07 checked the race with refresh, generic login failure, and continued rejection of revoked refresh credentials after re-enable. |
| Already-issued JWTs after role change or disable | **Pass** · AUTH05 checked that the token retained its effective permissions until expiry. |
| Five wrong passwords and 15-minute lockout | **Pass** · AUTH04 validated the fifth attempt, stored lockout interval and identical public 401 responses for wrong, unknown, locked and disabled states. |
| Password validation and revocation | **Pass** · AUTH04 covered incorrect current password and policy failures, plus caller-only update. AUTH05 confirmed all-device refresh revocation. |

## MySQL, Services regression and operational checks

| Case | Result and evidence |
|---|---|
| Fresh MySQL schema | **Pass** · AUTH12 applied all five migrations using the normal setup command and verified all six business tables and foreign keys plus Identity, refresh and audit relationships. |
| Services-only upgrade | **Pass** · AUTH12 applied the enrollment migrations to a test schema with an edited catalog row and subscriber count. Full catalog snapshots matched. |
| Pre-Identity business-data upgrade | **Pass** · AUTH12 added a historical enrollment and payment before applying `AddStaffIdentity`. All existing business rows matched afterward. Legacy actor fields stayed null. |
| Starter seed count and totals | **Pass** · Both schemas imported 14 starter enrollments and six charge attempts. The starter totals reconciled to $131.84 and catalog counts stayed at their existing values. |
| Repeat seed | **Pass** · Both runs reported 14 added and then 0 added. MySQL snapshots confirmed the second run kept later fixture edits and all other business rows. |
| Admin bootstrap repeatability | **Pass** · Both schemas were started twice. Each had the three roles and one Admin. The original password still worked and the alternate configured bootstrap password was rejected after restart. |
| Credentialed CORS at port 3000 | **Pass** · AUTH05 used Edge on `http://localhost:3000`. AUTH12 verified 204 preflight with exact origin and credentials headers. |
| Credentialed CORS at port 3002 | **Pass** · AUTH12 verified 204 preflight with the exact origin and credentials headers for `http://localhost:3002`. |
| Services HTTP regression | **Pass** · AUTH06 ran BE09 against the API and MySQL. Operators, pagination, writes, the create Location header and soft delete passed. |
| Services frontend checks | **Pass** · The existing pagination and validation scripts passed. The normal app built in the browser suite, and TypeScript and ESLint passed. |
| Documented .http scenarios | **Pass** · httpYac ran all 30 requests and 41 assertions over HTTPS with exit code 0. It used fresh cookies, synthetic staff, and a disposable MySQL schema. |
| Git credential scan | **Pass** · Zero candidates across 5 backend commits and 18 frontend commits reachable from local refs, their blobs, and the current files. The scan compared three configured local values and checked known credential patterns without printing any values. This is a pattern-based check of the local repos. |

The final runs passed. During verification, the first HTTPS test needed a Windows-compatible temporary certificate chain, a browser logout check timed out before passing on rerun, and one lint run picked up a concurrent browser build. The final checks ran after the test build was cleaned up. NuGet reported the existing `NU1902` advisory for MySqlConnector 2.4.0.

## Reproduce from the repository root

Start local MySQL and configure the API's connection in .NET user secrets. The browser check uses installed Microsoft Edge.

```powershell
npm.cmd ci --prefix .\frontend
npm.cmd ci --prefix .\backend\checks\AUTH05
npx.cmd --yes httpyac@6.16.7 --version
foreach ($suite in @('AUTH04', 'AUTH05', 'AUTH06', 'AUTH07', 'AUTH08', 'AUTH12')) {
    dotnet run --project ".\backend\checks\$suite"
    if ($LASTEXITCODE -ne 0) { throw "$suite failed" }
}
node .\backend\checks\AUTH12\scan-credentials.mjs
```

From `frontend`, run the source checks after the browser check finishes.

```powershell
.\node_modules\.bin\tsc.cmd --noEmit --incremental false
npm.cmd run lint
.\node_modules\.bin\tsx.cmd .\scripts\check-services-pagination.ts
.\node_modules\.bin\tsx.cmd .\scripts\check-service-validation.ts
```

AUTH12 uses cached httpYac, a temporary localhost certificate trusted only by the check, and the checked-in .http requests. The [Windows setup and manual checks](../README.md) cover signing in through the normal UI and running the .http requests against a review API you start yourself. The [read-only MySQL queries](../checks/enrollment-workbench.sql) verify the six business tables, foreign keys and fixture totals.
