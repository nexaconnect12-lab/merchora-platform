# Requires cached platform test dependencies and the existing Chromium installation.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    dotnet test tests/Merchora.Tests -c Release --no-restore --filter 'FullyQualifiedName~OrderSandboxTests|FullyQualifiedName~MultiStoreTests' --verbosity minimal
    if ($LASTEXITCODE) { throw 'Order rehearsal failed' }
    dotnet build tools/commerce-simulator -c Release --no-restore --verbosity quiet
    if ($LASTEXITCODE) { throw 'Simulator build failed' }
    node --test tools/commerce-simulator/acceptance.mjs
    if ($LASTEXITCODE) { throw 'Browser scenario failed' }
    node --test scripts/release/*.test.mjs
    if ($LASTEXITCODE) { throw 'Release policy tests failed' }
    node scripts/release/assessment.mjs | Out-Null
    if ($LASTEXITCODE -ne 2) { throw 'Expected commercial launch HOLD' }
    Write-Output 'Isolated Phase 12 checks passed. Commercial launch remains on HOLD.'
    $global:LASTEXITCODE=0
} finally { Pop-Location }
