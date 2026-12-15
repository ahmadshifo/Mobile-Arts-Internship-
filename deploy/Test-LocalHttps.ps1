$ErrorActionPreference = 'Stop'

function Invoke-Compose {
    & docker compose @args
    if ($LASTEXITCODE -ne 0) {
        throw "Docker Compose exited with code $LASTEXITCODE."
    }
}

$productionFiles = @('-f', 'compose.yaml', '-f', 'compose.prod.yaml', '-f', 'compose.https-check.yaml')
$developmentFiles = @('-f', 'compose.yaml', '-f', 'compose.override.yaml')
$curlOptions = @('--silent', '--show-error', '--fail', '--max-time', '20', '--noproxy', 'localhost',
    '--resolve', 'localhost:80:127.0.0.1', '--resolve', 'localhost:443:127.0.0.1')
$certificate = Join-Path ([IO.Path]::GetTempPath()) "mobibox-ca-$([Guid]::NewGuid()).crt"
$previousDomain = $env:DOMAIN
$productionStartAttempted = $false
$OutputEncoding = [Text.UTF8Encoding]::new($false)

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    Get-Command curl.exe -ErrorAction Stop | Out-Null
    if (-not (Invoke-Compose @developmentFiles ps --status running --quiet proxy)) {
        throw 'Start MobiBox Lite in Docker before running the HTTPS check.'
    }

    $env:DOMAIN = 'localhost'
    Invoke-Compose @productionFiles config --quiet
    $admin = Get-Credential -Message 'Enter your MobiBox Lite Admin email and password.'
    if (-not $admin) {
        throw 'An Admin login is required for the refresh cookie check.'
    }

    Write-Host 'Starting the loopback HTTPS check with the production configuration.'
    $productionStartAttempted = $true
    Invoke-Compose @productionFiles up -d --no-build --wait
    Invoke-Compose @productionFiles cp 'proxy:/data/caddy/pki/authorities/local/root.crt' $certificate

    $redirect = & curl.exe @curlOptions --head --output NUL --write-out '%{redirect_url}' 'http://localhost/'
    if ($LASTEXITCODE -ne 0 -or $redirect -ne 'https://localhost/') {
        throw 'HTTP did not redirect to the local HTTPS address.'
    }

    $health = & curl.exe @curlOptions --cacert $certificate 'https://localhost/api/health'
    if ($LASTEXITCODE -ne 0 -or ($health | ConvertFrom-Json).status -ne 'healthy') {
        throw 'The HTTPS health check failed.'
    }
    Write-Host 'PASS: HTTP redirect, HTTPS certificate, and application health.'

    $login = @{
        email = $admin.UserName
        password = $admin.GetNetworkCredential().Password
    } | ConvertTo-Json -Compress
    $headers = $login | & curl.exe @curlOptions --cacert $certificate --dump-header - --output NUL `
        --header 'Origin: https://localhost' --header 'Content-Type: application/json' `
        --data-binary '@-' 'https://localhost/api/auth/login'
    if ($LASTEXITCODE -ne 0) {
        throw 'HTTPS sign-in failed. Check your current Admin email and password.'
    }

    $cookie = $headers | Where-Object { $_ -match '^set-cookie:\s*MobiBox\.StaffRefresh=' } | Select-Object -First 1
    foreach ($flag in @('Secure', 'HttpOnly', 'SameSite=Strict')) {
        if ($cookie -notmatch ";\s*${flag}(?:;|$)") {
            throw "The staff refresh cookie is missing $flag."
        }
    }

    $cookiePair = (($cookie -replace '^set-cookie:\s*', '') -split ';', 2)[0]
    "Cookie: $cookiePair" | & curl.exe @curlOptions --cacert $certificate --output NUL `
        --header 'Origin: https://localhost' --header '@-' --request POST 'https://localhost/api/auth/refresh'
    if ($LASTEXITCODE -ne 0) {
        throw 'The staff session could not be refreshed over HTTPS.'
    }
    Write-Host 'PASS: HTTPS Admin sign-in, Secure/HttpOnly/SameSite=Strict cookie, and session refresh.'
    Invoke-Compose @productionFiles ps -a
} finally {
    $env:DOMAIN = $previousDomain
    try {
        if ($productionStartAttempted) {
            Write-Host 'Restoring MobiBox Lite at http://localhost.'
            Invoke-Compose @developmentFiles up -d --no-build --wait
        }
    } finally {
        Remove-Item -LiteralPath $certificate -ErrorAction SilentlyContinue
        Pop-Location
    }
}
