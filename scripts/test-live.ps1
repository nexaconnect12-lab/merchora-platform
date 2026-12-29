param([switch]$NoBuild, [string]$Filter = 'Category=Live', [switch]$NativeMobile)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
Set-Location $repoPath

if (-not (Test-Path infrastructure/.env)) { throw 'Configure ignored infrastructure/.env with local credentials before running live tests.' }
git check-ignore --quiet infrastructure/.env
if ($LASTEXITCODE -ne 0) { throw 'Refusing to load credentials from an environment file that is not ignored.' }
$localSettings = @{}
foreach ($line in Get-Content infrastructure/.env) {
    if ($line -match '^([A-Z_]+)=(.*)$') { $localSettings[$Matches[1]] = $Matches[2] }
}
foreach ($settingName in @('PLATFORM_DB_PASSWORD','KEYCLOAK_ADMIN','KEYCLOAK_ADMIN_PASSWORD')) {
    if ([string]::IsNullOrWhiteSpace($localSettings[$settingName]) -or $localSettings[$settingName].StartsWith('replace-with-')) {
        throw "Configure a private local value for $settingName before running live tests."
    }
}
$composeFiles = @('-f','infrastructure/compose.yml')
if (Test-Path '.artifacts/development/https.json') { $composeFiles += @('-f','infrastructure/compose.https.yml') }
docker compose --env-file infrastructure/.env @composeFiles up -d --wait --wait-timeout 120
if ($LASTEXITCODE -ne 0) { throw 'Development infrastructure startup failed.' }
$discoveryUrl = 'http://127.0.0.1:8080/realms/merchora/.well-known/openid-configuration'
$identityReady = $false
$readinessDeadline = [DateTime]::UtcNow.AddMinutes(2)
$attempt = 0
while ([DateTime]::UtcNow -lt $readinessDeadline) {
    try { $null = Invoke-RestMethod $discoveryUrl -TimeoutSec 5; $identityReady = $true; break }
    catch {
        $attempt++
        if ($attempt % 10 -eq 0) { Write-Output 'Waiting for Keycloak startup and public realm import...' }
        Start-Sleep -Seconds 1
    }
}
if (-not $identityReady) { throw 'Public Keycloak realm did not become ready within the two-minute startup budget; inspect local Keycloak startup logs.' }

$artifactsPath = Join-Path $repoPath '.artifacts/live'
if (-not $NoBuild) {
    if ($IsWindows -and (Get-NetTCPConnection -State Listen -LocalPort 3000 -ErrorAction SilentlyContinue)) {
        throw 'Stop the verified owned Seller web process before dependency restoration; Windows may lock native Node modules.'
    }
    # Separate artifacts avoid overwriting DLLs held by the user's running development hosts on Windows.
    dotnet restore Merchora.slnx --artifacts-path $artifactsPath -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Live-suite dependency restore failed.' }
    dotnet build Merchora.slnx --artifacts-path $artifactsPath -c Release --no-restore -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Live-suite build failed.' }
    Push-Location (Join-Path $repoPath 'apps/seller-web')
    try {
        npm ci --ignore-scripts --no-fund --audit=false
        if ($LASTEXITCODE -ne 0) { throw 'Seller web dependency install failed.' }
        $previousTelemetry = $env:NEXT_TELEMETRY_DISABLED
        try { $env:NEXT_TELEMETRY_DISABLED = '1'; npm run build }
        finally { $env:NEXT_TELEMETRY_DISABLED = $previousTelemetry }
        if ($LASTEXITCODE -ne 0) { throw 'Seller web build failed.' }
        if ($IsLinux) { npx playwright install --with-deps chromium }
        else { npx playwright install chromium }
        if ($LASTEXITCODE -ne 0) { throw 'Chromium installation failed.' }
    } finally { Pop-Location }
}
$databaseSettings = [System.Data.Common.DbConnectionStringBuilder]::new()
$databaseSettings['Host'] = '127.0.0.1'
$databaseSettings['Database'] = 'merchora'
$databaseSettings['Username'] = 'merchora'
$databaseSettings['Password'] = $localSettings['PLATFORM_DB_PASSWORD']
$testEnvironment = @{
    MERCHORA_LIVE_MOBILE_ACTIVATED = $(if ((Test-Path '.artifacts/development/https.json') -and (Get-Content '.artifacts/development/https.json' -Raw | ConvertFrom-Json).enabled) { '1' } else { '0' })
    MERCHORA_MOBILE_NATIVE = $(if ($NativeMobile) { '1' } else { '0' })
    MERCHORA_LIVE_TESTS = '1'
    MERCHORA_LIVE_REPO_ROOT = $repoPath
    MERCHORA_LIVE_KEYCLOAK = 'http://localhost:8080'
    MERCHORA_LIVE_ADMIN = $localSettings['KEYCLOAK_ADMIN']
    MERCHORA_LIVE_ADMIN_PASSWORD = $localSettings['KEYCLOAK_ADMIN_PASSWORD']
    MERCHORA_LIVE_DATABASE = $databaseSettings.ConnectionString
    MERCHORA_LIVE_API_DLL = Join-Path $artifactsPath 'bin/Merchora.Api/release/Merchora.Api.dll'
    MERCHORA_LIVE_GATEWAY_DLL = Join-Path $artifactsPath 'bin/Merchora.Gateway/release/Merchora.Gateway.dll'
}
$previousEnvironment = @{}
try {
    foreach ($key in $testEnvironment.Keys) {
        $previousEnvironment[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $testEnvironment[$key], 'Process')
    }
    $hangTimeout = if ($NativeMobile) { '25m' } elseif ($env:WEB_TEST_PHASE4 -eq '1' -or $env:WEB_TEST_LINK -eq '1') { '13m' } elseif ($env:WEB_TEST_ANDROID_PORT -or $env:WEB_TEST_PHASE6 -eq '1') { '6m' } elseif ($Filter -eq 'FullyQualifiedName~AndroidSplitFixture') { '6m' } elseif ($Filter -match 'SellerWebUsesRealBrowser|Category=Live') { '3m' } else { '90s' }
    dotnet test tests/Merchora.Tests/Merchora.Tests.csproj --artifacts-path $artifactsPath -c Release --no-build --filter $Filter --logger trx --blame-hang-timeout $hangTimeout
    if ($LASTEXITCODE -ne 0) { throw 'Live security tests failed; review test results and any reported cleanup failure.' }
}
finally {
    foreach ($key in $previousEnvironment.Keys) { [Environment]::SetEnvironmentVariable($key, $previousEnvironment[$key], 'Process') }
}
