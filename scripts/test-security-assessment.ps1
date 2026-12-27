# Internal assurance only. Run from a trusted Windows checkout with cached dependencies.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $revision=git rev-parse HEAD
    if ($LASTEXITCODE -or !$revision) { throw 'Missing source revision' }
    $dir=Join-Path (Get-Location) '.artifacts/security'
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $report=Join-Path $dir 'internal.json'
    $result=[ordered]@{revision=$revision; started=[datetime]::UtcNow; decision='HOLD'; independent=$false; state='running'}
    $result | ConvertTo-Json | Set-Content $report
    try {
        node scripts/release/security.mjs
        if ($LASTEXITCODE) { throw 'Review inventory failed' }
        node --test scripts/release/*.test.mjs
        if ($LASTEXITCODE) { throw 'Release controls failed' }
        $trx=[guid]::NewGuid().ToString()+'.trx'
        dotnet test tests/Merchora.Tests -c Release --no-restore --filter 'FullyQualifiedName~CustomerAuthenticationTests|FullyQualifiedName~ReviewV2AuthorityTests' --results-directory $dir --logger "trx;LogFileName=$trx"
        if ($LASTEXITCODE) { throw 'Authority checks failed' }
        $tests=([xml](Get-Content (Join-Path $dir $trx) -Raw)).TestRun
        foreach ($class in 'CustomerAuthenticationTests','ReviewV2AuthorityTests') {
            if (!($tests.TestDefinitions.UnitTest.TestMethod | Where-Object { $_.className -like "*.$class" })) { throw 'Missing authority suite' }
        }
        $counts=$tests.ResultSummary.Counters
        if (!$counts.passed -or $counts.total -ne $counts.passed) { throw 'Incomplete authority checks' }
        $result.authorityChecks=[int]$counts.passed
        & ./scripts/test-staging.ps1
        node scripts/staging/custody.mjs
        if ($LASTEXITCODE) { throw 'Custody verification failed' }
        $health=Get-Content .artifacts/operations/health.json -Raw | ConvertFrom-Json
        if (!$health.success -or $health.load.requests -ne 48 -or $health.load.errors -ne 0) { throw 'Missing staging evidence' }
        $result.healthSha256=(Get-FileHash .artifacts/operations/health.json).Hash
        $result.observed=@('identity','authorization','recovery','custody','ingress','release')
        $result.remaining=@('independent review of all controls','privacy review','physical devices','supply chain review')
        node scripts/release/security.mjs
        if ($LASTEXITCODE -or (git rev-parse HEAD) -ne $revision) { throw 'Source changed during assessment' }
        $result.state='passed'
    } catch {
        $result.state='failed'
        throw
    } finally {
        $result.finished=[datetime]::UtcNow
        $result | ConvertTo-Json | Set-Content $report
    }
} finally { Pop-Location }
