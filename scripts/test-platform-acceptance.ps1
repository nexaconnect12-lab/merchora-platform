param([switch]$JointRehearsal)
# Joint rehearsal uses the dedicated emulator and current live artifacts. See docs/modules/customer-seller-integration.md.
$ErrorActionPreference='Stop'
$previous=$env:FLUTTER_SUPPRESS_ANALYTICS,$env:DOTNET_CLI_TELEMETRY_OPTOUT,$env:NEXT_TELEMETRY_DISABLED
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:FLUTTER_SUPPRESS_ANALYTICS='true'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:NEXT_TELEMETRY_DISABLED='1'
    node --test scripts/platform/*.test.mjs
    if($LASTEXITCODE){throw 'Inventory tests failed'}
    & "$PSScriptRoot/test-release-readiness.ps1"
    if($LASTEXITCODE){throw 'Readiness regression failed'}
    node --test apps/studio-web/*.test.mjs
    if($LASTEXITCODE){throw 'Studio regression failed'}
    dotnet build tools/commerce-simulator -c Release --no-restore --verbosity quiet
    if($LASTEXITCODE){throw 'Simulator build failed'}
    node --test tools/commerce-simulator/acceptance.mjs
    if($LASTEXITCODE){throw 'Commerce rehearsal failed'}
    if($JointRehearsal){
        dotnet build Merchora.slnx --artifacts-path .artifacts/live -c Release --no-restore -m:1
        if($LASTEXITCODE){throw 'Live artifact build failed'}
        & "$PSScriptRoot/test-customer-seller.ps1" -NoBuild
        if($LASTEXITCODE){throw 'Customer and Seller rehearsal failed'}
    }else{Write-Output 'Joint emulator rehearsal excluded from this run.'}
    node scripts/platform/inventory.mjs
    if($LASTEXITCODE){throw 'Inventory failed'}
    Write-Output 'Private regression complete. Review skipped cases separately. Commercial release stays on HOLD.'
} finally {
    $env:FLUTTER_SUPPRESS_ANALYTICS,$env:DOTNET_CLI_TELEMETRY_OPTOUT,$env:NEXT_TELEMETRY_DISABLED=$previous
    Pop-Location
}
