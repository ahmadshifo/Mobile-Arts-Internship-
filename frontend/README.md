# MobiBox Lite

Services, Subscribers, and public checkout use the .NET API and MySQL. Development SMS and billing use the API's local adapters.

| Feature | Data source |
|---|---|
| Services list, search, operator filter, counts, edit by ID, create, status and delete | .NET API and MySQL |
| Operator dropdowns in Services | MySQL `operators` through `GET /api/operators` |
| Subscribers list, detail, unsubscribe and refund | .NET API and MySQL through `/api/subscriptions` |
| Public checkout, verification and receipt | .NET API and MySQL through `/api/checkout` |

## Local setup

Use the frontend and backend in the same `task_1` working tree. Start MySQL and configure `ConnectionStrings:MobiBox` in .NET user secrets, then apply migrations. For testing checkout and refunds, use the backend instructions to migrate and seed a separate review schema. [MySQL configuration and review setup](../backend/README.md)

For a fresh frontend install, run these commands from `task_1`. An existing `.env.local` takes precedence over `.env.example`.

```powershell
Set-Location .\frontend
npm.cmd ci
if (-not (Test-Path .env.local)) { Copy-Item .env.example .env.local }
```

Configure the .NET API address in `frontend/.env.local`.

```dotenv
NEXT_PUBLIC_API_URL=http://localhost:5284/api
```

Restart the frontend after changing the address. A production build embeds the configured public URL. Use the same hostname and scheme for both apps so the browser can send the checkout cookie across ports.

## Start the application

Open two PowerShell terminals, each starting in `task_1`. Use port 3002 for the frontend. The API's development CORS configuration accepts both `http://localhost:3000` and `http://localhost:3002`.

**Terminal 1 — .NET API and MySQL**

When using the review database, start the API from the same PowerShell session where you set `ConnectionStrings__MobiBox`. Configure the first Admin and JWT signing key before starting the API. [First staff Admin](../backend/README.md#first-staff-admin)

```powershell
if ((Get-Service MySQL84).Status -ne 'Running') { Start-Service MySQL84 }
dotnet run --project .\backend\src\MobiBoxLite.API -c Release --launch-profile http
```

**Terminal 2 — frontend**

```powershell
Set-Location .\frontend
npm.cmd run dev -- --port 3002
```

Open [Staff sign in](http://localhost:3002/login), [Services](http://localhost:3002/services), [Subscribers](http://localhost:3002/subscribers), or [Checkout](http://localhost:3002/checkout/mobile-number).

## Verify checkout on Windows

Use the backend review database and run the Development API against it. Open Checkout and use the same host and scheme for both apps, such as `http://localhost:3002` for Next.js and `http://localhost:5284` for .NET. Choose Kuwait, enter `55502918`, review the current offer and accept the terms. Select **Send code**, then refresh. Verification should reopen with the same masked number and remaining attempts. [Backend review database](../backend/README.md)

Read the SMS in a PowerShell terminal configured for the same review database. Enter its current four digits on the verification page.

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet run --project .\backend\src\MobiBoxLite.API -c Release --no-launch-profile -- read-development-sms '+96555502918'
```

Refresh the receipt and note its subscription ID and trial date. Sign in as staff, then open Subscribers and search for `96555918`. The matching detail should show the same subscription ID and agreed price. In a private browser window, open `/checkout/subscribed` directly to see the recovery link.

## Staff sessions

Sign in with a review staff account. The Services and Subscribers routes wait for the API to resolve the session before showing staff content. Reload restores the session with the API's HttpOnly refresh cookie. The access token lives in Redux memory.

To check an Admin-created account, open Subscribers while signed out and use the initial password at **Staff sign in**. Reload the **Password change required** page, enter the initial password and a new one, then sign in again with the new password. Expect Subscribers to open. To change an existing password or sign out, open the account menu in the sidebar and select **Change password** or **Log out**. After logout, Back and reload should require sign-in. Public Checkout opens at its own current step.

All staff roles can view Services and Subscribers. Admins and Editors can create, edit, and change service status. Admins can also delete services and unsubscribe active customers. The refund option appears when the API returns an eligible charge.

Admins can open **Users** to create staff and change another account's role or enabled status. To check the setup, create a review Editor, sign out, and sign in with the Editor's initial password. Complete the password change and sign in again. As Admin, reopen Users to see the recorded last login, disable the review account, and reload to confirm the status.

The AUTH-08 through AUTH-11 browser checks use Edge, the installed frontend dependencies, and a disposable schema on the configured local MySQL server. Run them from `task_1`.

```powershell
npm.cmd ci --prefix .\backend\checks\AUTH05
dotnet run --project .\backend\checks\AUTH08
```

### Follow checkout through renewal and refund

1. Complete the CloudPlay checkout described above. In Subscribers, find it by the masked phone digits and compare its receipt code. During the trial, expect **$0.00** paid and an empty charge history.
2. In MySQL Workbench, select the review schema and use the query below to read `first_due_utc` for the receipt. In a PowerShell session configured for that schema, run the development billing command at that timestamp and seven days later. Expect a **$0.99** first payment and a **$0.99** renewal for the standard CloudPlay offer. [Development billing command](../backend/README.md#windows-billing-check)
3. Set `Billing__DevelopmentUtcNow` to one minute after the simulated renewal in the API terminal and restart the API. Refresh the enrollment, select **Unsubscribe**, choose a reason, and check **Refund the last charge**. Expect **Unsubscribed**, **No renewal**, **$0.99** net paid, and a **−$0.99** refund linked to the renewal.
4. Restart Next.js and the .NET API with the same ports, MySQL connection, and staff issuer settings. Reopen the enrollment and rerun the query. Expect the same subscription code and three ledger entries.

Run the two billing passes from the repository root in the review PowerShell session. The last line prints the UTC value to use when advancing the API clock for cancellation.

```powershell
$project = '.\backend\src\MobiBoxLite.API'
$firstDue = [DateTimeOffset]::Parse((Read-Host 'first_due_utc from Workbench')).ToUniversalTime()
$renewalDue = $firstDue.AddDays(7)
dotnet run --project $project -c Release --no-launch-profile -- run-development-billing ($firstDue.ToString('o'))
dotnet run --project $project -c Release --no-launch-profile -- run-development-billing ($renewalDue.ToString('o'))
$renewalDue.AddMinutes(1).ToString('o')
```

```sql
SELECT s.subscription_code, s.status,
       DATE_FORMAT(s.trial_ends_at, '%Y-%m-%dT%H:%i:%s.%fZ') AS first_due_utc,
       s.next_renewal_at, s.cancellation_reason,
       c.charge_id, c.kind, c.amount_usd, c.result, c.original_charge_id
FROM subscriptions AS s
LEFT JOIN charges AS c ON c.subscription_id = s.subscription_id
WHERE s.subscription_code = 'SUB-...'
ORDER BY c.charge_id;
```

## Verify a service in MySQL Workbench

1. Open **Services → Create service**, give the test a unique name and carrier command, save it, and note the service ID on the success screen.
2. In Workbench, select the same MySQL schema that the API uses. Substitute the returned numeric ID for `123` and run the query below.
3. Refresh the Services list, edit the test service, and toggle its status. Rerun the query after each change.
4. Delete that test service from its edit screen using the confirmation dialog. The API returns 204, the list omits the record, and a by-ID read returns 404. The query still returns the row with a populated `deleted_at`.

```sql
SELECT s.service_id, s.name, s.price_usd, s.operator_id, o.name AS operator_name,
       s.status, s.subscriber_count, s.created_at, s.deleted_at
FROM services AS s
JOIN operators AS o ON o.operator_id = s.operator_id
WHERE s.service_id = 123;
```

## Data behavior

Services reads every page from `GET /api/services` before displaying search results, filters or summary counts. Create and edit send an operator ID. The API assigns the service ID, creation time and initial subscriber count. Each write uses the saved API record. Status changes use `PATCH /api/services/{id}/status` with `{"status":"Paused"}` or `{"status":"Active"}`. If the catalog request fails, the Services screen offers a retry.

Subscribers uses server-side filtering, pagination, status counts, and net paid. Enrollments retain their service history when a catalog entry is archived. Checkout uses a session cookie to restore verification or a saved receipt after refresh.

`subscribers.seed.json` supplies the 14 starter enrollments for the explicit development seed command. `db.json` retains the original catalog and enrollment fixture for comparison.

## Frontend checks

Run from `frontend`.

```powershell
npx.cmd --no-install tsx scripts/check-service-validation.ts
npx.cmd --no-install tsx scripts/check-services-pagination.ts
npx.cmd --no-install tsc --noEmit
npm.cmd run lint
npm.cmd run build
```

For a production-mode preview, run the standalone server from PowerShell after the build.

```powershell
Copy-Item public .next/standalone/ -Recurse -Force
Copy-Item .next/static .next/standalone/.next/ -Recurse -Force
$env:PORT = '3002'
$env:HOSTNAME = '127.0.0.1'
node .next/standalone/server.js
```
