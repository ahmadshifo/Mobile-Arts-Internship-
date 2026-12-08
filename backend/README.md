## EF Core and MySQL versions

The backend targets .NET 10 LTS. This internship build uses Pomelo 9.0.0 with EF Core 9.0.23 and the local `dotnet-ef` 9.0.23 tool. Pomelo 9.0.0 targets EF Core 9, whose Microsoft support ended on November 10, 2026.

The API reads its MySQL connection from `ConnectionStrings:MobiBox`. For a new local install, start MySQL and set the connection in .NET user secrets from the repository root. Use a MySQL account with permissions to use the local database and apply migrations.

```powershell
if ((Get-Service MySQL84).Status -ne 'Running') { Start-Service MySQL84 }
$project = '.\backend\src\MobiBoxLite.API'
$mysqlUser = Read-Host 'MySQL user'
$mysqlPassword = Read-Host 'MySQL password' -AsSecureString
$mysqlCredential = [PSCredential]::new($mysqlUser, $mysqlPassword)
$database = [System.Data.Common.DbConnectionStringBuilder]::new()
$database['Server'] = '127.0.0.1'
$database['Port'] = 3306
$database['Database'] = 'mobibox_lite'
$database['User ID'] = $mysqlUser
$database['Password'] = $mysqlCredential.GetNetworkCredential().Password
$database['DateTimeKind'] = 'Utc'
dotnet user-secrets set 'ConnectionStrings:MobiBox' ($database.get_ConnectionString()) --project $project
Remove-Variable mysqlPassword, mysqlCredential, database
```

Apply migrations before starting the API. For a schema-only update, run the following from the repository root.

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
Push-Location .\backend
dotnet tool restore
dotnet ef database update --project .\src\MobiBoxLite.Infrastructure --startup-project .\src\MobiBoxLite.API
Pop-Location
```

## First staff Admin

`AddStaffIdentity` adds the staff and refresh tables and the nullable Services audit fields. After migrating, configure `Auth:BootstrapAdmin:Email`, `Auth:BootstrapAdmin:FullName`, and `Auth:BootstrapAdmin:Password` for the API. Use .NET user secrets for local development. On startup the API seeds the Admin, Editor, and Viewer roles. It provisions the configured Admin once when the staff store is empty. Starts with all three settings omitted seed the roles and leave the first Admin pending. Later restarts preserve the existing account and password.

Use the following settings for a fresh local install. The issuer and audience identify staff tokens for this app. The API requires an access lifetime of **15 minutes** and a refresh lifetime of **7 days**.

| Setting | Local value or placeholder |
|---|---|
| `Jwt:Issuer` | `MobiBoxLite` |
| `Jwt:Audience` | `MobiBoxLite.Staff` |
| `Jwt:AccessTokenMinutes` | `15` |
| `Jwt:RefreshTokenDays` | `7` |
| `Jwt:SigningKey` | `<generated base64 key with at least 32 random bytes>` |
| `Auth:BootstrapAdmin:Email` | `<first Admin email>` |
| `Auth:BootstrapAdmin:FullName` | `<first Admin name>` |
| `Auth:BootstrapAdmin:Password` | `<first Admin password>` |

Run this once from the repository root to generate the key and save the settings in .NET user secrets. Use at least eight characters, uppercase, lowercase, and a number for the first Admin password. Deployment uses the corresponding settings in secret configuration.

```powershell
$project = '.\backend\src\MobiBoxLite.API'
$bootstrap = Get-Credential -Message 'First staff Admin email and password'
$bootstrapName = Read-Host 'First staff Admin full name'
$key = New-Object byte[] 32
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($key)
$rng.Dispose()
@{
    'Jwt:Issuer' = 'MobiBoxLite'
    'Jwt:Audience' = 'MobiBoxLite.Staff'
    'Jwt:AccessTokenMinutes' = '15'
    'Jwt:RefreshTokenDays' = '7'
    'Jwt:SigningKey' = [Convert]::ToBase64String($key)
    'Auth:BootstrapAdmin:Email' = $bootstrap.UserName
    'Auth:BootstrapAdmin:FullName' = $bootstrapName
    'Auth:BootstrapAdmin:Password' = $bootstrap.GetNetworkCredential().Password
} | ConvertTo-Json -Compress | dotnet user-secrets set --project $project
Remove-Variable key, bootstrap, bootstrapName
```

With the local MySQL connection configured, `dotnet run --project .\backend\checks\AUTH04` exercises login, lockout, password change, and staff route restrictions over HTTP. It creates and removes its own test schema and generates temporary test credentials.

## Staff refresh and logout

For local browser development use `http://localhost:3000` or `http://localhost:3002` for the frontend and `http://localhost:5284` for the API. These frontend origins are configured in `appsettings.Development.json`. The API returns the exact allowed origin and `Access-Control-Allow-Credentials: true`. Use the same hostname and scheme on both ports. For an HTTPS setup, run both apps on HTTPS and set the exact frontend origin in `Cors:FrontendOrigins`, for example `Cors:FrontendOrigins:0` in user secrets. Production staff session requests require HTTPS.

- Send login, refresh, password change, and logout from an allowed origin. Browser calls use `credentials: "include"`. PowerShell clients must supply the allowed `Origin` explicitly.
- `POST /api/auth/login` and `POST /api/auth/refresh` return `{ accessToken, expiresAt, user }`. Refresh takes an empty body. The host-only `MobiBox.StaffRefresh` cookie uses `/api/auth`, `Secure`, `HttpOnly`, and `SameSite=Strict`. Each successful rotation starts a new seven-day window. The API rejects an expired, consumed, or revoked credential with 401.
- `POST /api/auth/logout` takes the signed-in bearer and returns 204. The API revokes that login's refresh sessions and expires the cookie. Disabling staff through Identity or changing their password revokes their outstanding refresh credentials across devices. Issued access JWTs retain their original permissions until their 15-minute expiry.

From the repository root, install the test driver once with `npm.cmd ci --prefix .\backend\checks\AUTH05`, then run `dotnet run --project .\backend\checks\AUTH05` with local MySQL and Microsoft Edge installed. The check uses a disposable schema and an isolated browser profile. Its blank test page has the origin `http://localhost:3000` and sends real requests to the API. To use installed Google Chrome, set `$env:MOBIBOX_BROWSER_CHANNEL = 'chrome'` for the check.

## Staff route permissions and Services audit

| API operation | Staff access after changing the initial password |
|---|---|
| Read Services, Operators and Subscribers | Viewer, Editor, Admin |
| Create or edit a service, activate or pause it | Editor, Admin |
| Soft-delete a service | Admin |
| Unsubscribe a customer, including an eligible refund | Admin |
| List and create staff, change a role, enable or disable another staff account | Admin |
| Open development OpenAPI or Scalar | Admin |

The API requires a staff bearer token by default. A missing or expired token receives 401. A valid token without the required permission receives 403. Both responses use Problem Details. Restricted staff can read their own profile, change their password and sign out. Login and cookie-based refresh are public staff-auth entry points. Customer Checkout uses its own session throughout, including verification and receipt access.

Run `dotnet run --project .\backend\checks\AUTH06` from the repository root with local MySQL running. The check starts its own API, creates synthetic staff and two paid enrollments, exercises all roles, runs the Services HTTP regression, and removes its test database.

To inspect Services attribution in an existing review database, select its schema in MySQL Workbench and run this read-only query after a staff member creates or changes a service. On creation, both emails identify the creator. Edits, status transitions and soft deletes replace the updater. Repeated identical writes and automated subscriber-count changes preserve both actors. Historical rows can have an unknown creator.

```sql
SELECT s.service_id, s.name, s.status, s.created_at, s.deleted_at,
       creator.Email AS created_by, updater.Email AS updated_by
FROM services AS s
LEFT JOIN AspNetUsers AS creator ON creator.Id = s.created_by_user_id
LEFT JOIN AspNetUsers AS updater ON updater.Id = s.updated_by_user_id
ORDER BY s.service_id DESC;
```

## Staff management

After completing the initial password change, an Admin can list and create staff at `/api/users`, replace one user's role at `PUT /api/users/{id}/role`, and enable or disable a user at `PATCH /api/users/{id}/status`. The list and write responses expose `id`, `email`, `fullName`, `role`, `isEnabled`, `mustChangePassword`, and UTC `lastLoginAt`. New staff are enabled and must change their initial password. `lastLoginAt` is null until their first successful login.

Run `dotnet run --project .\backend\checks\AUTH07` from the repository root with local MySQL running. The check migrates its own disposable schema, exercises the four staff routes and their session effects, and removes the schema when finished.

The [API requests](src/MobiBoxLite.API/MobiBoxLite.API.http) use httpYac to carry cookies, tokens, and user IDs between steps and check the responses. Use a local review schema with a synthetic bootstrap Admin. Start the API with the `https` launch profile and trust its local development certificate so the client's cookie jar can send the Secure cookie. The client command below uses the trusted OS certificate store.

```powershell
dotnet dev-certs https --trust
dotnet run --project .\backend\src\MobiBoxLite.API --launch-profile https
```

In a separate PowerShell window at the repository root, set the request variables and run the file. The commands generate a fresh test email and passwords for each run.

```powershell
$reviewAdmin = Get-Credential -Message 'Local review Admin email and password'
$env:MOBIBOX_HTTP_API = 'https://localhost:7264'
$env:NODE_USE_SYSTEM_CA = '1'
$env:MOBIBOX_HTTP_ADMIN_JSON = @{ email = $reviewAdmin.UserName; password = $reviewAdmin.GetNetworkCredential().Password } | ConvertTo-Json -Compress
$env:MOBIBOX_HTTP_TEST_EMAIL = 'auth07-' + [Guid]::NewGuid().ToString('N') + '@example.test'
$env:MOBIBOX_HTTP_INITIAL_PASSWORD_JSON = ConvertTo-Json -Compress ('Aa1' + [Guid]::NewGuid().ToString('N'))
$env:MOBIBOX_HTTP_NEW_PASSWORD_JSON = ConvertTo-Json -Compress ('Aa1' + [Guid]::NewGuid().ToString('N'))
Remove-Variable reviewAdmin
npx.cmd --yes httpyac@6.16.7 send backend/src/MobiBoxLite.API/MobiBoxLite.API.http --all --output none --output-failed none
```

Expect exit code 0, with assertions for Editor creation, both forbidden self-changes, first-login password change, refresh rotation, role changes, and disabled login. Close the request shell when finished. The [acceptance report](docs/auth-12-acceptance.md) lists the automated commands and results.

## Verify staff access and sessions on Windows

1. Start both apps against a review schema and open `http://localhost:3002/users` as the seeded Admin. Create an Editor and a Viewer. In a private window, sign in with an initial password, complete **Password change required**, and sign in again with the new password.
2. As Viewer, open Services and Subscribers, then visit `/services/new` and `/users` directly. Expect **Access denied** on both routes. As Editor, confirm the service edit and status controls appear. As Admin, confirm Delete and the eligible unsubscribe and refund controls appear.
3. While signed in, reload Services. Expect the session to restore. After 15 minutes, open Subscribers to trigger renewal. Use **Log out**, then Back and reload. Both should require sign-in. Public Checkout should still open independently.
4. As Admin, change the review user's role and have them reload. The new role applies after refresh. Disable the review user, then check that their next refresh and fresh login are refused. Previously issued access tokens keep their permissions until expiry.

## Subscriber and checkout development data

`AddEnrollmentPersistence` adds `subscribers`, `subscriptions`, `charges`, and `otp_challenges`. A normal EF database update applies the schema. To also import the original example enrollments, run the explicit `seed-development` command. It applies pending migrations, imports missing starter rows, prints how many it added, and exits.

For a repeatable Windows check, open a new PowerShell session in the repository root. The following uses your existing local MySQL credentials and targets a separate schema named `mobibox_task2_review`. The MySQL user needs permission to create that schema or it must already exist.

```powershell
$project = '.\backend\src\MobiBoxLite.API'
$secretId = ([xml](Get-Content "$project\MobiBoxLite.API.csproj" -Raw)).Project.PropertyGroup.UserSecretsId
$settings = Get-Content "$env:APPDATA\Microsoft\UserSecrets\$secretId\secrets.json" -Raw | ConvertFrom-Json
$connection = [System.Data.Common.DbConnectionStringBuilder]::new()
$connection.set_ConnectionString($settings.'ConnectionStrings:MobiBox')
$connection['Database'] = 'mobibox_task2_review'
$env:ConnectionStrings__MobiBox = $connection.get_ConnectionString()
$env:DOTNET_ENVIRONMENT = 'Development'
$fixture = (Resolve-Path '.\frontend\subscribers.seed.json').Path
dotnet run --project $project -c Release --no-launch-profile -- seed-development $fixture
```

Repeat the last command. An empty review schema yields **14 added** on the first run and **0 added** on the second. Close the review shell when finished. If the frontend has its own checkout, point `$fixture` at its original `subscribers.seed.json`.

In MySQL Workbench, double-click the review schema, open the read-only verification script, and run all statements. Expect six business tables, six required foreign keys marked `OK`, 14 distinct starter enrollments, six payment attempts and zero OTP challenges on a fresh import. [Workbench queries](checks/enrollment-workbench.sql)

With the MySQL 8.4 client installed, you can also inspect the review schema from PowerShell. The client prompts for its password.

```powershell
$mysql = Join-Path $env:ProgramFiles 'MySQL\MySQL Server 8.4\bin\mysql.exe'
$reviewUser = Read-Host 'Local MySQL user'
$reviewSchema = Read-Host 'Review schema'
& $mysql --host=127.0.0.1 --user=$reviewUser --password --database=$reviewSchema --execute='SHOW TABLES; SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;'
```

- Each enrollment has a generated `subscription_id`. The 14 source IDs identify imported enrollments across reruns. Each masked source identity receives an unverified synthetic phone from `+12025550101` through `+12025550114` and retains its original display mask. A subscriber can have multiple enrollments.
- The import resolves four services against the existing catalog and resolves the billing carrier separately. Eight original rows use another carrier. The five original catalog subscriber counts supply a historical baseline of **48,230**.
- The six itemized payment attempts settle **$4.95**. A further **$126.89** of opening balances brings the 14 displayed totals to **$131.84**. The failed attempt contributes zero. Unrecorded rates and charge counts stay null. Starter dates supplied only as calendar dates use midnight in their database fields. The five original activity entries retain their supplied local times.
- Subsequent imports skip each existing starter enrollment and its charge history, including later staff edits. Checkout creates new challenges for new requests. The historical pending enrollments contain no usable OTP or verified phone.

## Admin enrollment reads

Both enrollment endpoints require a staff access token and a completed first-password change. Admin, Editor, and Viewer can read enrollments.

- `GET /api/subscriptions?phone=482&serviceId=1&status=Active&page=1&pageSize=8` searches the digits visible in the phone mask. Rows are ordered by subscription ID. Status counts apply the phone and service filters before the selected status. Service choices come from all enrollment history, including archived services.
- `GET /api/subscriptions/{id}` uses the enrollment's `subscriptionId` and returns 404 for an unknown ID. Both endpoints calculate net USD from the opening balance and settled payments and refunds. Detail includes the itemized charge history and the service name recorded at enrollment.

To check locally, keep the PowerShell session configured for the review schema above. Configure the first Admin and signing key, then start an API job on a separate loopback port.

```powershell
$api = 'http://127.0.0.1:15284'
$apiJob = Start-Job -ArgumentList (Get-Location).Path, $project, $api -ScriptBlock {
    param($root, $project, $api)
    Set-Location -LiteralPath $root
    dotnet run --project $project -c Release --no-launch-profile -- --urls $api
}
```

Run `Receive-Job $apiJob -Keep` until the API reports it is listening. Then run the following in the same shell. Expect 14 total enrollments and a detail response with **$9.90** paid, six itemized charges, and a masked phone ending in **482**.

```powershell
$staff = Get-Credential -Message 'Enter your staff email and password'
$body = @{ email = $staff.UserName; password = $staff.GetNetworkCredential().Password } | ConvertTo-Json
$login = Invoke-RestMethod "$api/api/auth/login" -Method Post -Headers @{ Origin = 'http://localhost:3000' } -ContentType 'application/json' -Body $body
Remove-Variable body, staff
$headers = @{ Authorization = "Bearer $($login.accessToken)" }
(Invoke-RestMethod "$api/api/subscriptions" -Headers $headers).totalCount
$match = Invoke-RestMethod "$api/api/subscriptions?phone=482&serviceId=1" -Headers $headers
Invoke-RestMethod "$api/api/subscriptions/$($match.items[0].subscriptionId)" -Headers $headers
Stop-Job -Job $apiJob
Remove-Job -Job $apiJob
```

## Public checkout

Read `GET /api/checkout/offers/{serviceId}` for an active offer. Keep its checkout cookie for `POST /api/checkout/start`, `POST /api/checkout/resend`, `POST /api/checkout/verify` and `GET /api/checkout/receipt`. On page load, `GET /api/checkout/session` restores the masked number, agreed offer, remaining attempts, and code deadlines, or reports a verified session. `DELETE /api/checkout/session` retires checkout access and a pending code. The activated enrollment and billing history stay in MySQL. The browser must include credentials for cross-origin requests from a configured frontend origin. Use the same site and scheme for the frontend and API. HTTPS is required outside loopback development.

Start and verify accept a UUID in `Idempotency-Key`. Reuse the key to retry the same request, and use a fresh verify key for each new code entry. Start commits the pending enrollment, agreed price, carrier, consent, terms version and challenge together. Verify activates that enrollment once. The receipt is available to its checkout cookie for the remainder of the 24-hour session.

The development offer maps LB, KW and AE to the three fixture carriers. Four-digit codes expire after five minutes. Resending requires a 30-second wait and replaces the code. A session has three sends including the initial delivery and three verification attempts across sends. The development SMS adapter captures an encrypted message on the challenge in the same transaction. The local CLI decrypts the latest available message using the API's Data Protection key ring. A live SMS provider requires its own adapter.

Trial time starts at verification. A zero-day trial runs its first billing attempt during activation. Other plans become due at the trial end. The receipt includes the cancellation command when the catalog operator is also the biller.

### Windows checkout check

Use the review-schema PowerShell session from the development data setup above. Run the setup command again to apply pending migrations. Start a separate API job and wait for `Receive-Job $checkoutJob -Keep` to show the listening address.

```powershell
$api = 'http://127.0.0.1:15285'
$checkoutJob = Start-Job -ArgumentList (Get-Location).Path, $project, $api -ScriptBlock {
    param($root, $project, $api)
    Set-Location -LiteralPath $root
    dotnet run --project $project -c Release --no-launch-profile -- --urls $api
}
```

In the same shell, start a checkout and read the four digits from the local development inbox.

```powershell
$offer = Invoke-RestMethod "$api/api/checkout/offers/1" -SessionVariable checkout
$start = @{ serviceId = 1; countryCode = 'KW'; nationalNumber = '55500918'; acceptedTerms = $true
            offerVersion = $offer.offerVersion; termsVersion = $offer.termsVersion } | ConvertTo-Json
Invoke-RestMethod "$api/api/checkout/start" -Method Post -WebSession $checkout -ContentType application/json -Body $start -Headers @{ 'Idempotency-Key' = [guid]::NewGuid().ToString() }
dotnet run --project $project -c Release --no-build --no-launch-profile -- read-development-sms '+96555500918'
$body = @{ code = (Read-Host 'Four-digit code') } | ConvertTo-Json
$verifyKey = @{ 'Idempotency-Key' = [guid]::NewGuid().ToString() }
Invoke-RestMethod "$api/api/checkout/verify" -Method Post -WebSession $checkout -ContentType application/json -Body $body -Headers $verifyKey
Invoke-RestMethod "$api/api/checkout/receipt" -WebSession $checkout
curl.exe -s -o NUL -w '%{http_code}' "$api/api/checkout/receipt"
Stop-Job $checkoutJob
Remove-Job $checkoutJob
```

Expect a subscription code and a masked phone ending in **918** from the authenticated checkout session. The final request uses a fresh client and should return **404**.

## Development billing and staff cancellation

Billing uses the price and cycle accepted at enrollment. Trial days are 24-hour periods. Daily and weekly renewals keep their UTC schedule. Monthly renewals keep the original day when the month has it and use the last day in shorter months. A late run processes one due period and advances to the next future date on the schedule.

A declined payment records a failed attempt and schedules one retry after 24 hours. A second decline ends billing and marks the enrollment Failed. Active enrollments count during the trial and retry period. Activation adds one to the Services count, and cancellation or terminal failure removes that contribution. The migration counts previously verified enrollments once. Imported fixtures retain their historical counts and stay outside scheduled billing. Pausing or archiving a service closes checkout for that offer. Existing active enrollments keep their accepted billing schedule.

`POST /api/subscriptions/{id}/unsubscribe` requires an unrestricted Admin, including when a refund is requested. Send a UUID in `Idempotency-Key` and a body such as `{"reason":"Customer request","refundChargeId":null}`. The other reasons are **Operator request**, **Suspected fraud**, and **Billing complaint**. Use the `refundableCharge.chargeId` returned by the detail endpoint. The API verifies that the selected payment is the latest settled, unrefunded payment and that its full amount is within the current net balance. Imported transactions and opening balances are historical. Cancellation clears the renewal date and stores the actor, reason, time, and any linked refund together.

The development adapter simulates settlement. Set `Billing__DevelopmentDeclinedAttempts` to `1` to decline the first attempt of each period or `2` to decline both. Set `Billing__RunAutomatically=true` to process due enrollments every 15 seconds in the Development API. The one-shot command also accepts a fixed UTC time. The optional `Billing__DevelopmentUtcNow` setting fixes the Development API clock for repeatable scenarios.

### Windows billing check

Apply the migrations in a fresh review schema using the seed command above. Follow the Windows checkout steps through verification for service 1. Use the same shell and database to process its trial boundary. The first command should add zero attempts, the second one attempt, and the third zero again.

```powershell
$receipt = Invoke-RestMethod "$api/api/checkout/receipt" -WebSession $checkout
$due = ([DateTimeOffset]$receipt.trialEndsAt).ToUniversalTime()
dotnet run --project $project -c Release --no-launch-profile -- run-development-billing ($due.AddSeconds(-1).ToString('o'))
dotnet run --project $project -c Release --no-launch-profile -- run-development-billing ($due.ToString('o'))
dotnet run --project $project -c Release --no-launch-profile -- run-development-billing ($due.ToString('o'))
```

In MySQL Workbench, select the review schema and run this query with the subscription code from the receipt. Expect one **$0.99** settled payment and a renewal date seven days after the trial end.

```sql
SELECT s.trial_ends_at, s.next_renewal_at, c.amount_usd, c.result
FROM subscriptions AS s
JOIN charges AS c ON c.subscription_id = s.subscription_id
WHERE s.subscription_code = 'SUB-...' AND c.kind = 'Payment';
```

## BE-02 · Services database design

Both BE-02 design decisions were recorded on 24 November 2026.

### Tables and relationship

Each service belongs to exactly one operator. An operator may have zero or many services. The required foreign key `services.operator_id` points to `operators.operator_id`. This one-to-many relationship needs no junction table. The checkout and subscriber tables in the full application ERD belong to later work.

| Table | Column | MySQL type | Purpose and constraints |
|---|---|---|---|
| operators | operator_id | INT | Auto-increment primary key. |
| operators | name | VARCHAR(100) | Required and unique. Supplies the operator dropdown and display name. |
| services | service_id | INT | Auto-increment primary key. Exposed as `id` in the API. |
| services | operator_id | INT | Required foreign key. Restrict deleting an operator that has service records. |
| services | name, provider | TEXT each | Service name and content provider. Trim at input and require a nonblank value. |
| services | category | ENUM | Games, Video, Education, Health & fitness, News. |
| services | description | VARCHAR(120) | Optional description. |
| services | price_usd | DECIMAL(10,2) | Exact USD amount. Enforce `0 < price_usd <= 50`. Exposed as `price`. Store two decimal places. |
| services | cycle | ENUM | Daily, Weekly, Monthly. |
| services | trial_days | TINYINT | Allowed values are 0, 1, 3 and 7. |
| services | keyword | VARCHAR(10) | Validate 2–10 uppercase ASCII letters. |
| services | shortcode | VARCHAR(6) | Validate 3–6 ASCII digits. Text storage preserves leading zeros such as `0123`. |
| services | notification_url | TEXT | Require a valid absolute URL starting with `https://`. |
| services | send_welcome_sms | BOOLEAN | Whether the service sends a welcome SMS. |
| services | status | ENUM | Active or Paused. Paused services stay visible in the admin list. |
| services | subscriber_count | INT | Nonnegative. The API returns this as `subscribers`. Start newly created services at zero and preserve the seeded counts. |
| services | created_at | DATETIME(6) | Server-assigned UTC creation time. |
| services | deleted_at | DATETIME(6) | Nullable UTC deletion time. Starts at NULL. |
| services | created_by_user_id, updated_by_user_id | CHAR(36) each | Nullable staff identifiers referencing AspNetUsers.Id. |

The API returns `operatorId` from the foreign key and `operatorName` from the related operator. Create and edit requests identify the operator by ID. The server manages the record ID, subscriber count, timestamps and staff attribution.

### Constraints and API behavior

- **Duplicate carrier commands.** Create a unique index on `(operator_id, keyword, shortcode)`. Cedar Mobile can have one service using `PLAY` and `1234`. Gulf Connect can independently use the same pair. During edit, exclude the current service's ID from the duplicate lookup. Map a conflict on this specific index to HTTP 409, including when two simultaneous saves pass the initial application check.
- **Soft deletion.** A successful DELETE sets `deleted_at` and returns 204. An EF Core query filter on `DeletedAt == null` hides the row from list results, pagination totals and by-ID reads. Later requests for that ID return 404. The row remains available in MySQL for historical reference.
- **Deleted codes.** A soft-deleted service keeps its keyword and shortcode reserved for its operator. The unique index covers every service row. Create and update duplicate checks must include soft-deleted rows and return HTTP 409 on a conflict.
- **Deployment.** EF Core Code First migrations create the schema, constraints and seed records. MySQL Workbench can then inspect the generated tables.

### Seed data from the Services design

Seed the operators once with stable IDs: 1 = Cedar Mobile, 2 = Gulf Connect, 3 = Nova Telecom. The operator IDs below are proposed seed identifiers. The five service IDs and display values follow the design.

| Service ID | Service | Provider | Operator ID | USD | Cycle | Trial days | Subscribers | Status |
|---:|---|---|---:|---:|---|---:|---:|---|
| 1 | CloudPlay Games | PixelForge Studio | 1 | 0.99 | Weekly | 1 | 18,420 | Active |
| 2 | Reels Video | Frameline Media | 2 | 1.49 | Weekly | 3 | 12,905 | Active |
| 3 | Kids Learn | BrightSteps | 3 | 2.99 | Monthly | 7 | 6,310 | Active |
| 4 | FitDaily | Pulse Labs | 1 | 0.49 | Daily | 0 | 9,870 | Paused |
| 5 | Headline Hub | Inkwell News | 2 | 0.99 | Weekly | 0 | 725 | Paused |

The initial unfiltered list should read **5 services · 3 active**. For fields absent from the list design, use the matching edit design and the original frontend mock seed when implementing the migration.

### Confirmed design decisions · 24 November 2026

1. **Carrier command reuse.** After soft deletion, the same operator cannot reuse the service’s keyword and shortcode combination. Another operator may use the same pair.
2. **USD prices.** Store `price_usd` as `DECIMAL(10,2)` and use C# `decimal` for the price. The allowed range remains greater than zero and at most $50. The existing frontend schema checks this range and currently accepts inputs with more than two decimal places.
