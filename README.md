# MobiBox Lite

The admin frontend uses the local .NET API for the service catalog and a separate mock API for subscriptions.

| Feature | Data source |
|---|---|
| Services list, search, operator filter, counts, edit by ID, create, status and delete | .NET API and MySQL |
| Operator dropdowns in Services | MySQL `operators` through `GET /api/operators` |
| Subscribers list and detail, unsubscribe and simulated refund | Local mock API and `frontend/db.json` |
| Public checkout, verification and receipt | Browser demo with a masked number in session storage |

## Local setup

Use the frontend and backend in the same `task_1` working tree. The backend targets .NET 10 and reads its development connection string from the API project's `ConnectionStrings:MobiBox` user secret. The existing development schema is `mobibox_lite`. The MySQL Windows service on this machine is `MySQL84`.

For a fresh frontend install, run these commands from `task_1`. An existing `.env.local` takes precedence over `.env.example`.

```powershell
Set-Location .\frontend
npm.cmd ci
if (-not (Test-Path .env.local)) { Copy-Item .env.example .env.local }
```

Configure these addresses in `frontend/.env.local`.

```dotenv
NEXT_PUBLIC_DOTNET_API_URL=http://localhost:5284/api
NEXT_PUBLIC_MOCK_API_URL=http://localhost:3001
```

Existing installations can keep `NEXT_PUBLIC_API_URL` for the mock server. An explicit `NEXT_PUBLIC_MOCK_API_URL` takes precedence. Restart the frontend after changing an address. Production mode also requires a new build because Next.js includes public environment variables in the browser bundle.

## Start the application

Open three PowerShell terminals, each starting in `task_1`. On this machine port 3000 is occupied. Use port 3002 for the frontend. The API's development CORS configuration accepts both `http://localhost:3000` and `http://localhost:3002`.

**Terminal 1 — .NET API and its existing MySQL database**

```powershell
if ((Get-Service MySQL84).Status -ne 'Running') { Start-Service MySQL84 }
dotnet run --project .\backend\src\MobiBoxLite.API\MobiBoxLite.API.csproj --launch-profile http
```

**Terminal 2 — frontend**

```powershell
Set-Location .\frontend
npm.cmd run dev -- --port 3002
```

**Terminal 3 — subscriber mock** (needed for the Subscribers screens)

```powershell
Set-Location .\frontend
npm.cmd run api
```

Open [Services](http://localhost:3002/services), [Subscribers](http://localhost:3002/subscribers), or the [checkout demo](http://localhost:3002/checkout/mobile-number). The demo verification code is `1234`.

## Verify a service in MySQL Workbench

1. Open **Services → Create service**, give the test a unique name and carrier command, save it, and note the service ID on the success screen.
2. In Workbench, connect to the same local MySQL instance as the API. Substitute the returned numeric ID for `123` and run the query below.
3. Refresh the Services list, edit the test service, and toggle its status. Rerun the query after each change.
4. Delete that test service from its edit screen using the confirmation dialog. The API returns 204, the list omits the record, and a by-ID read returns 404. The query still returns the row with a populated `deleted_at`.

```sql
SELECT s.service_id, s.name, s.price_usd, s.operator_id, o.name AS operator_name,
       s.status, s.subscriber_count, s.created_at, s.deleted_at
FROM mobibox_lite.services AS s
JOIN mobibox_lite.operators AS o ON o.operator_id = s.operator_id
WHERE s.service_id = 123;
```

## Data behavior

Services reads every page from `GET /api/services` before displaying search results, filters or summary counts. Create and edit send an operator ID. The API assigns the service ID, creation time and initial subscriber count. Each write uses the saved API record. Status changes use `PATCH /api/services/{id}/status` with `{"status":"Paused"}` or `{"status":"Active"}`. If the catalog request fails, the Services screen offers a retry.

Mock subscribers carry their own service names and historical IDs. Their detail screen displays the stored label. A matching MySQL service ID does not establish a relationship. A catalog edit or deletion affects only MySQL. A mock unsubscribe or refund updates the subscriber fixture only. Live subscriber counts and cross-feature service links require a shared subscriber backend.

## Frontend checks

Run from `frontend`.

```powershell
npx.cmd --no-install tsx scripts/check-service-validation.ts
npx.cmd --no-install tsx scripts/check-services-pagination.ts
npx.cmd --no-install tsc --noEmit
npm.cmd run lint
npm.cmd run build
```

For a production-mode preview, use `npm.cmd run start -- --port 3002` after the build.
