param([Parameter(Mandatory)][ValidatePattern('^emulator-[0-9]+$')][string]$Device)
# Use a disposable MerchoraFull AVD only. This test controls Chrome and temporary port mappings.
$ErrorActionPreference='Stop'
$prior=$env:NEXT_TELEMETRY_DISABLED,$env:FLUTTER_SUPPRESS_ANALYTICS
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $name=adb -s $Device emu avd name | Select-Object -First 1
    if($LASTEXITCODE -or $name.Trim() -notmatch '^MerchoraFull[A-Za-z0-9]+$'){throw 'Dedicated MerchoraFull AVD required'}
    if(Get-NetTCPConnection -State Listen -LocalPort 443,15885,15886 -ErrorAction SilentlyContinue){throw 'Staging ports busy'}
    $env:NEXT_TELEMETRY_DISABLED='1'
    $env:FLUTTER_SUPPRESS_ANALYTICS='true'
    & ./scripts/build-staging.ps1
    if($LASTEXITCODE){throw 'Service build failed'}
    Push-Location apps/seller-web
    try {
        npm run build
        if($LASTEXITCODE){throw 'Seller build failed'}
    } finally {Pop-Location}
    Push-Location apps/customer-mobile
    try {
        flutter build apk --debug --no-pub -t integration_test/split_test.dart
        if($LASTEXITCODE){throw 'Android build failed'}
    } finally {Pop-Location}
    node scripts/staging/apps.mjs $Device
    if($LASTEXITCODE){throw 'Application staging failed'}
} finally {
    $env:NEXT_TELEMETRY_DISABLED,$env:FLUTTER_SUPPRESS_ANALYTICS=$prior
    Pop-Location
}
