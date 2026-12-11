param([switch]$Apply, [switch]$Enable)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
Set-Location $repoPath
if ($Enable -and -not $Apply) { throw 'Enable requires Apply.' }
node scripts/mobile-development.mjs preview
if ($LASTEXITCODE -ne 0) { throw 'Mobile review preflight failed.' }
if (-not $Apply) { Write-Output 'Preview only. Apply prepares HTTPS; Enable is explicit after validation.'; return }
if (-not (Test-Path 'apps/seller-web/.next/BUILD_ID')) { throw 'Build Seller web before applying the shared HTTPS profile.' }
if (-not (Test-Path '.artifacts/development/https.json') -and (Get-NetTCPConnection -State Listen -LocalPort 3000,5000,5100,8443,5443 -ErrorAction SilentlyContinue)) {
    throw 'Stop conflicting development listeners before the first issuer transition; no process was terminated.'
}
node scripts/mobile-development.mjs prepare
if ($LASTEXITCODE -ne 0) { throw 'Mobile HTTPS preparation failed.' }
docker compose --env-file infrastructure/.env -f infrastructure/compose.yml -f infrastructure/compose.https.yml up -d --wait --wait-timeout 120
if ($LASTEXITCODE -ne 0) { throw 'Shared HTTPS identity startup failed.' }
$ready = $false
$deadline = [DateTime]::UtcNow.AddSeconds(120)
while ([DateTime]::UtcNow -lt $deadline) {
    try { $metadata = Invoke-RestMethod 'http://localhost:8080/realms/merchora/.well-known/openid-configuration' -TimeoutSec 3; $ready = $metadata.issuer -eq 'https://localhost:8443/realms/merchora' } catch {}
    if ($ready) { break }
    Start-Sleep -Milliseconds 500
}
if (-not $ready) { throw 'Shared identity did not advertise the reviewed HTTPS issuer.' }
& (Join-Path $PSScriptRoot 'start-mobile-development.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Development process startup failed.' }
node scripts/mobile-development.mjs $(if ($Enable) { 'enable' } else { 'configure' })
if ($LASTEXITCODE -ne 0) { throw 'Mobile development activation failed; inspect the reported phase.' }
