$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    node --test apps/studio-web/*.test.mjs
    if ($LASTEXITCODE) { throw 'Studio acceptance failed' }
    npm --prefix apps/seller-web test
    if ($LASTEXITCODE) { throw 'Seller regression failed' }
    node --test scripts/release/*.test.mjs
    if ($LASTEXITCODE) { throw 'Release checks failed' }
    node scripts/release/assessment.mjs | Out-Null
    if ($LASTEXITCODE -ne 2) { throw 'Expected launch HOLD' }
    Write-Output 'Phase 14 isolated checks passed. Launch remains on HOLD.'
    $global:LASTEXITCODE=0
} finally { Pop-Location }
