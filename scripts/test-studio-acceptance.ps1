#Requires -Version 7.0
# Consolidated private Seller web checks. Physical device evidence is recorded separately.
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
$telemetry = $env:NEXT_TELEMETRY_DISABLED
try {
    $env:NEXT_TELEMETRY_DISABLED = '1'
    $revision = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot identify source revision.' }
    $changes = git status --porcelain -- apps/seller-web services/platform tests/Merchora.Tests scripts/test-live.ps1 scripts/test-studio-originals.ps1
    if ($LASTEXITCODE) { throw 'Cannot inspect Studio sources.' }
    if ($changes) { Write-Warning 'Local Studio changes present. Results describe the working tree.' }
    $run = Join-Path $repo ('.artifacts/studio-acceptance/' + [Guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $run
    $project = 'tests/Merchora.Tests/Merchora.Tests.csproj'
    dotnet build Merchora.slnx --artifacts-path .artifacts/live -c Release -m:1 -v:q
    if ($LASTEXITCODE) { throw 'Release build failed.' }
    dotnet test $project --artifacts-path .artifacts/live -c Release --no-build --filter 'Category!=Live' --results-directory $run --logger 'trx;LogFileName=offline.trx'
    if ($LASTEXITCODE) { throw 'Regression tests failed.' }
    $results = ([xml](Get-Content (Join-Path $run 'offline.trx') -Raw)).TestRun.Results.UnitTestResult
    foreach ($suite in 'StudioTests','OriginalTests','GalleryTests','StudioSkuTests','StudioGtinTests') {
        $cases = @($results | Where-Object { $_.testName -like "*.$suite.*" })
        if (!$cases.Count -or @($cases | Where-Object outcome -ne 'Passed').Count) {
            throw "Missing, skipped or failed Studio suite: $suite"
        }
    }

    Push-Location apps/seller-web
    try {
        npm run check
        if ($LASTEXITCODE) { throw 'Type check failed.' }
        foreach ($suite in 'studio.test.ts','draft-facts.test.ts','barcode.test.mjs','label-text.test.mjs','identification.test.mjs','readiness.test.mjs','quick-vault.test.mjs') {
            if (!(Test-Path -LiteralPath "tests/$suite")) { throw "Missing Seller suite: $suite" }
        }
        $report = Join-Path $run 'seller.xml'
        node --test --test-reporter=junit "--test-reporter-destination=$report" 'tests/*.test.ts' 'tests/*.test.mjs'
        if ($LASTEXITCODE) { throw 'Seller tests failed.' }
        $xml = [xml](Get-Content $report -Raw)
        $count = $xml.SelectNodes('//testcase').Count
        if (!$count -or $xml.SelectNodes('//skipped|//failure|//error').Count) { throw 'Incomplete Seller test run.' }
        Write-Output "Seller tests passed: $count"
        node tests/quick-browser.mjs
        if ($LASTEXITCODE) { throw 'Offline quick capture restart failed.' }
        npm run build
        if ($LASTEXITCODE) { throw 'Production build failed.' }
    } finally { Pop-Location }

    # Reject a successful CLI exit with no matching live test or a stale report.
    $directory = 'tests/Merchora.Tests/TestResults'
    $before = @(Get-ChildItem $directory -Filter *.trx -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName)
    & "$PSScriptRoot/test-studio-originals.ps1" -NoBuild
    $fresh = @(Get-ChildItem $directory -Filter *.trx | Where-Object { $_.FullName -notin $before })
    if ($fresh.Count -ne 1) { throw 'Expected one fresh live test report. Run without concurrent live tests.' }
    $live = @(([xml](Get-Content $fresh[0].FullName -Raw)).TestRun.Results.UnitTestResult)
    if ($live.Count -ne 1 -or $live[0].outcome -ne 'Passed' -or
        $live[0].testName -notlike '*.SellerWebUsesRealBrowserLoginAndPrivateServerSessions') {
        throw 'Private Seller browser acceptance was not verified.'
    }
    Write-Output "Studio web checks passed (base $revision). Physical phones and phase closeout remain separate."
} finally {
    $env:NEXT_TELEMETRY_DISABLED = $telemetry
    Pop-Location
}
