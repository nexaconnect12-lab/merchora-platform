# Local rehearsal only. Never publishes or issues release authority.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    node --test scripts/release/*.test.mjs
    if($LASTEXITCODE){throw 'Release tests failed'}
    node scripts/release/stores.mjs
    if($LASTEXITCODE){throw 'Store checks failed'}
    foreach($role in 'seller','customer'){
        Push-Location "apps/$role-mobile"
        try {
            flutter analyze --no-pub
            if($LASTEXITCODE){throw "$role analysis failed"}
            flutter test --no-pub --concurrency=1 --reporter expanded
            if($LASTEXITCODE){throw "$role tests failed"}
        } finally {Pop-Location}
    }
    # Test hosts share a process-wide pair of non-queuing decoder slots.
    # Serialize collections here while preserving concurrency inside each test.
    dotnet test tests/Merchora.Tests --no-restore -c Release --verbosity minimal -- xUnit.ParallelizeTestCollections=false
    if($LASTEXITCODE){throw 'Platform regression failed'}
    dotnet ef migrations has-pending-model-changes --no-build --configuration Release --project services/platform/Merchora.Infrastructure
    if($LASTEXITCODE){throw 'Migration check failed'}
    Push-Location apps/seller-web
    try {
        npm run check
        if($LASTEXITCODE){throw 'Seller web type check failed'}
        npm test
        if($LASTEXITCODE){throw 'Seller web regression failed'}
    } finally {Pop-Location}
    node scripts/release/assessment.mjs --report
    if($LASTEXITCODE){throw 'Report failed'}
    node scripts/release/assessment.mjs | Out-Null
    if($LASTEXITCODE -ne 2){throw 'Expected explicit release hold'}
    Write-Output 'Local readiness checks passed. Commercial launch remains on HOLD.'
    $global:LASTEXITCODE=0
} finally {Pop-Location}
