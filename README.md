# MobiBox Lite

Caddy serves the Next.js frontend and forwards `/api/*` to the ASP.NET Core API. Compose waits for MySQL, runs the EF Core migration bundle, and then starts the API, frontend, and proxy in that order. The API provisions the first staff Admin after the schema is ready.

## Local setup

Use Docker with the Compose v2 plugin. On Windows, start Docker Desktop with the WSL 2 engine and Linux containers. From the repository root, copy `.env.example` to `.env`.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
notepad .env
```

On Linux, use `cp .env.example .env` and edit the copy. Fill the two MySQL passwords, JWT signing key, and first Admin email and password. Use an Admin password with at least eight characters, including an uppercase letter, a lowercase letter, and a number.

Generate distinct MySQL passwords with `openssl rand -hex 24` and the JWT key with `openssl rand -base64 32`. If PowerShell is your only shell, generate all three values there and paste them into the corresponding fields in `.env`.

```powershell
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 32
try {
    foreach ($name in 'MYSQL_PASSWORD', 'MYSQL_ROOT_PASSWORD', 'Jwt__SigningKey') {
        $rng.GetBytes($bytes)
        $value = if ($name -eq 'Jwt__SigningKey') {
            [Convert]::ToBase64String($bytes)
        } else {
            [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
        }
        "$name=$value"
    }
} finally { $rng.Dispose() }
```

```sh
docker compose up --build
```

Open [http://localhost](http://localhost) and sign in with the configured first Admin. To run in the background, use `docker compose up -d --build --wait`. Use `docker compose ps -a` to see the healthy services and `migrator` with `Exited (0)`. Inspect migration or API logs with `docker compose logs migrator` or `docker compose logs -f api`.

Development publishes the API on `127.0.0.1:8080` and MySQL on `127.0.0.1:3306`. The Development OpenAPI document and Scalar UI are at `/openapi/v1.json` and `/scalar/v1` on the API port. Both endpoints require the existing Admin authorization. The [frontend guide](frontend/README.md) and [backend guide](backend/README.md) cover running without Docker.

## Check production HTTPS on Windows

With the local stack running, run `& .\deploy\Test-LocalHttps.ps1` from regular PowerShell and enter your existing MobiBox Lite Admin login. The script temporarily runs the production Compose settings on `localhost`, verifies Caddy's local certificate, checks the refresh cookie and session renewal, and restores the development stack. The check binds port 443 to loopback and needs that port available. Use a Linux test host and its DNS name for public certificate verification.

## Environment variables

| Where to set it | Variables | Purpose |
|---|---|---|
| Root `.env` | `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD`, `MYSQL_ROOT_PASSWORD` | Initialize MySQL and its database-scoped app account. Compose supplies the app credentials to the API and migrator. Use randomly generated hexadecimal passwords for fresh MySQL initialization. |
| Root `.env` | `Jwt__SigningKey`, `Jwt__Issuer`, `Jwt__Audience` | Sign and validate staff JWTs. The signing key is base64 for at least 32 random bytes. Keep it stable across releases. |
| Root `.env` | `Auth__BootstrapAdmin__Email`, `Auth__BootstrapAdmin__FullName`, `Auth__BootstrapAdmin__Password` | Create the first Admin when the staff store is empty. Change an existing Admin's password through the app. |
| Root `.env` | `DOMAIN` | Required in production. Use a DNS hostname such as `mobibox.example.com`. Caddy uses it for TLS and the API uses its HTTPS origin for browser authentication. |
| Root `.env` | `DEV_API_PORT`, `DEV_MYSQL_PORT` | Host port overrides for development. |
| Root `.env` | `APP_SUBNET`, `APP_DYNAMIC_RANGE`, `PROXY_IP` | Internal application subnet, range for automatic IP allocation, and the static proxy address trusted by the API. Set all three together if the default subnet overlaps a local network. |
| Compose | `Database__Host`, `Database__Name`, `Database__User`, `Database__Password` | Build the MySQL connection string at runtime. The existing `ConnectionStrings__MobiBox` setting remains available for direct .NET development. |
| Compose | `ASPNETCORE_ENVIRONMENT`, `DOTNET_ENVIRONMENT`, `Cors__FrontendOrigins__0`, `Cors__FrontendOrigins__2`, `Cors__FrontendOrigins__3`, `ReverseProxy__Address`, `DataProtection__KeysPath`, `CADDY_SITE`, `API_INTERNAL_URL` | Select the API environment and origins, trust Caddy, store Data Protection keys in a volume, and let Next.js reach the API internally at `http://api:8080`. |
| Frontend build | `NEXT_PUBLIC_API_URL` | The Docker build embeds `/api`. A directly run frontend can use an absolute value in `frontend/.env.local`. |

Choose `APP_DYNAMIC_RANGE` as a CIDR range inside `APP_SUBNET`, with `PROXY_IP` elsewhere in the same subnet. This reserves the proxy address for Caddy. For an existing `.env` using the default subnet, add `APP_DYNAMIC_RANGE=172.30.56.128/26`. Run `docker compose down` with your usual Compose files and project name, then start Compose again to recreate the application network and reattach the named volumes.

Keep `.env` private and restrict permissions on the Linux server with `chmod 600 .env`. MySQL uses the initialization variables when creating a fresh volume. Rotate existing database credentials in MySQL and update `.env` together.

## Deploy to Linux

1. Check out the release. Set `DOMAIN` and fresh credentials in `.env`. Point the domain's DNS records to the server. Allow TCP 80 and 443, plus UDP 443 for HTTP/3 if desired. Caddy needs outbound internet access for certificate issuance and renewal.
2. Use the explicit production files and a stable Compose project name for deployments and updates.

   ```sh
   docker compose -p mobibox-lite -f compose.yaml -f compose.prod.yaml config --quiet
   docker compose -p mobibox-lite -f compose.yaml -f compose.prod.yaml up -d --build --wait
   docker compose -p mobibox-lite -f compose.yaml -f compose.prod.yaml ps -a
   ```

3. Open the HTTPS domain and check `/api/health`. Confirm only Caddy has published ports. In the browser Network panel, check that the login response sets `MobiBox.StaffRefresh` with `Secure`, `HttpOnly`, and `SameSite=Strict`. Reload Services to check session restoration.

Use the Linux shell function below for the remaining commands, from the same deployed checkout.

```sh
mobibox() { docker compose -p mobibox-lite -f compose.yaml -f compose.prod.yaml "$@"; }
```

## Update and roll back

1. Record the deployed Git revision and image IDs. If moving the deployment to a fresh volume, archive the Data Protection keys while the API is running. Stop writes with `mobibox stop proxy frontend api`, then take a database backup.
2. Check out the new release. Update the upstream Caddy and MySQL images when their changes have been reviewed and tested. Run `mobibox up -d --build --wait`, then review `mobibox logs migrator` and `mobibox ps -a`.
3. If the old app supports the updated schema, stop the app services, check out the recorded release, and run `mobibox up -d --build --wait`. Keep the Docker project name and volume settings. If the schema is incompatible, restore the pre-update dump to a fresh database volume before starting the old release. Keep the current data volume for recovery. Use a Compose project name such as `mobibox-restore` to create fresh volumes and bring the original project down to release its ports and subnet before starting the recovery project.

Production keeps MySQL, Caddy certificates, and Data Protection keys in named volumes. Use `mobibox down` for a normal stop that preserves them. Reserve the volume-removal option for disposable environments.

## Back up and restore

Run these commands in Bash on the server. The dump includes app data, staff records, and migration history. Store it with restricted permissions. Replace `mobibox` with `docker compose` for a default development stack.

```sh
umask 077
mkdir -p backups
backup="backups/mobibox-$(date -u +%Y%m%dT%H%M%SZ).sql"
if mobibox exec -T db sh -c 'export MYSQL_PWD="$MYSQL_PASSWORD"; exec mysqldump --user="$MYSQL_USER" --single-transaction --quick --no-tablespaces --set-gtid-purged=OFF "$MYSQL_DATABASE"' > "$backup.partial"; then
  mv "$backup.partial" "$backup"
fi

# Optional key-ring archive for a restore to a different volume. Run while the API is running.
mobibox exec -T api tar -C /var/lib/mobibox/keys -czf - . > "${backup%.sql}-keys.tar.gz"
```

Restore to a newly initialized database with the corresponding release checked out. For recovery, set the Compose shell function to the recovery project described above. Point `backup` at the verified dump.

```sh
mobibox up -d --wait db
mobibox exec -T db sh -c 'export MYSQL_PWD="$MYSQL_PASSWORD"; exec mysql --user="$MYSQL_USER" "$MYSQL_DATABASE"' < "$backup"

# Run this if restoring a saved key ring.
mobibox run --rm --no-deps --build -T --entrypoint tar api -C /var/lib/mobibox/keys -xzf - < "${backup%.sql}-keys.tar.gz"

mobibox up -d --build --wait
```

## Verify a release

- Sign in as Admin and create a test Service, edit it, and toggle its status. Create an Editor and Viewer in Users and complete their required first password change. Check that the Editor can write Services and the Viewer can read them. Only the Admin should be able to delete a Service. See the [existing auth acceptance results](backend/docs/auth-12-acceptance.md) for the detailed permission matrix.
- Test development persistence with `docker compose down` and `docker compose up -d --wait`. Use `mobibox down` and `mobibox up -d --wait` for the production equivalent. Reopen the created Service. Use `ps -a` with the same Compose command to confirm four healthy services and the successful one-shot migrator.
- Check port mappings with `mobibox ps`, image sizes with `mobibox images`, and image layers with `docker image history --no-trunc "$(mobibox images -q api)"`. Report the installed size shown by Compose for the required official `mysql:8` image. Docker Hub lists the compressed download size for each platform. [MySQL image metadata](https://hub.docker.com/layers/library/mysql/8.4)

The current application uses development adapters for SMS and billing. Live Checkout delivery and settlement require real provider integrations. The existing Pomelo provider targets EF Core 9, which reached the end of Microsoft support in November 2026. A supported provider and EF Core upgrade is needed for ongoing production maintenance. [EF Core support policy](https://learn.microsoft.com/en-us/ef/core/what-is-new/index)
