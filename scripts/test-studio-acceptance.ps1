#Requires -Version 7.0
# Consolidated private Seller web checks. Physical device evidence is recorded separately.
param([ValidatePattern('^[0-9a-f]{40}$')][string]$CandidateRevision)

# A pinned run may be repeated from a documentation/runner-only closeout commit.
function Assert-StudioCandidate {
    $paths = @('.',':(exclude)docs/**',':(exclude)scripts/test-studio-acceptance.ps1')
    git merge-base --is-ancestor $CandidateRevision HEAD
    if ($LASTEXITCODE) { throw 'Candidate is not in this branch history.' }
    git diff --quiet $CandidateRevision -- @paths
    if ($LASTEXITCODE) { throw 'Tracked application, test or infrastructure inputs differ from candidate.' }
    $dirty = git status --porcelain --untracked-files=normal -- @paths
    if ($LASTEXITCODE -or $dirty) { throw 'Pinned acceptance requires clean implementation inputs.' }
    if ((git rev-parse HEAD) -ne $revision -or (Get-FileHash $runner -Algorithm SHA256).Hash -ne $runnerHash) {
        throw 'Revision or acceptance runner changed during validation.'
    }
}

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
$telemetry = $env:NEXT_TELEMETRY_DISABLED
try {
    $env:NEXT_TELEMETRY_DISABLED = '1'
    $revision = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot identify source revision.' }
    $runner = $PSCommandPath
    $runnerHash = (Get-FileHash $runner -Algorithm SHA256).Hash
    if ($CandidateRevision) {
        Assert-StudioCandidate
        $registrations = @(Get-Content services/platform/Merchora.Api/Program.cs |
            Where-Object { $_ -match 'IProductRecognitionProvider|ICaptureSuggestions' } |
            ForEach-Object { $_.Trim() })
        if ($registrations.Count -ne 2 -or
            'builder.Services.AddSingleton<IProductRecognitionProvider, MockRecognitionProvider>();' -notin $registrations -or
            'builder.Services.AddSingleton<ICaptureSuggestions, MockCaptureSuggestions>();' -notin $registrations) {
            throw 'Expected mock-only Studio provider registrations.'
        }
        dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure
        if ($LASTEXITCODE) { throw 'Studio EF model check failed.' }
    }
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
    $minimum = @{ StudioTests=1; OriginalTests=4; GalleryTests=5; StudioSkuTests=2; StudioGtinTests=5; StructuredFactTests=3 }
    if (@($results | Where-Object outcome -ne 'Passed').Count) { throw 'Non-live suite contains incomplete cases.' }
    foreach ($suite in $minimum.Keys) {
        $cases = @($results | Where-Object { $_.testName -like "*.$suite.*" })
        if ($cases.Count -lt $minimum[$suite] -or @($cases | Where-Object outcome -ne 'Passed').Count) {
            throw "Missing, skipped or failed Studio suite: $suite"
        }
    }

    foreach ($case in 'SyncResumesReplaysAndRechecksScopeWithoutReplacingPhotos',
        'EvidenceIsRevisionBoundAndDistinctFromConfirmation','RecordedRecognitionCanBeRetriedWithoutCompletingSellerReview',
        'ReviewRequiresCurrentScopedRevisionsAndCannotWriteConfirmedFacts','ReadinessFiltersBeforePagingAndReviewReturnsOnlyScopedSavedIndicators') {
        if (@($results | Where-Object testName -like "Merchora.Tests.*.$case").Count -ne 1) {
            throw "Expected one passing Studio case: $case"
        }
    }

    Push-Location apps/seller-web
    try {
        npm run check
        if ($LASTEXITCODE) { throw 'Type check failed.' }
        foreach ($suite in 'studio.test.ts','draft-facts.test.ts','barcode.test.mjs','label-text.test.mjs','identification.test.mjs','readiness.test.mjs','quick-vault.test.mjs','recognition.test.mjs','quick-browser.mjs','live-browser.mjs') {
            if (!(Test-Path -LiteralPath "tests/$suite")) { throw "Missing Seller suite: $suite" }
        }
        $report = Join-Path $run 'seller.xml'
        node --test --test-reporter=junit "--test-reporter-destination=$report" 'tests/*.test.ts' 'tests/*.test.mjs'
        if ($LASTEXITCODE) { throw 'Seller tests failed.' }
        $xml = [xml](Get-Content $report -Raw)
        $count = $xml.SelectNodes('//testcase').Count
        if (!$count -or $xml.SelectNodes('//skipped|//failure|//error').Count) { throw 'Incomplete Seller test run.' }
        $names = @($xml.SelectNodes('//testcase') | ForEach-Object { $_.GetAttribute('name') })
        foreach ($case in 'Vault authenticates scope, product names, order and exact photo bytes',
            'Vault refuses oversized snapshots before committing',
            'real QR pixels decode locally without returning unsafe payloads',
            'image cards require exact bytes and conflicting evidence withholds suggestions',
            'off, retryable failure, bounded usage and per-review cache',
            'Specifications validate units, category compatibility and claim evidence',
            'Changed lookup evidence drops old reference choices and preserves manual alternatives',
            'OCR cannot replace saved or pending confirmations even after unlocking manual edits',
            'Gallery query preserves false, trims names and accepts only supported filter types',
            'Review forwards only unique draft references on the scoped read-only route',
            'Studio permits only scoped summary and individual draft reads and explicit single saves') {
            if ($case -cnotin $names) { throw "Missing Seller acceptance case: $case" }
        }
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
    if ($CandidateRevision) {
        Assert-StudioCandidate
        $summary = [ordered]@{
            candidate=$CandidateRevision
            runnerSha256=$runnerHash
            completedUtc=[DateTimeOffset]::UtcNow.ToString('o')
            nonLivePassed=@($results).Count
            sellerPassed=$count
            livePassed=$live.Count
            offlineChromium='passed'
            model='aligned'
            providerRegistration='mock'
            storageCleanup='passed'
            physicalPhones='separate'
            ownerDecision='external'
        }
        $summary | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'exit.json')
        Write-Output "Pinned Studio exit checks passed for $CandidateRevision (runner $runnerHash)."
    }
    Write-Output "Studio web checks passed (base $revision). Physical phones and phase closeout remain separate."
} finally {
    $env:NEXT_TELEMETRY_DISABLED = $telemetry
    Pop-Location
}
