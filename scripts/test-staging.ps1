# Run from a trusted checkout with restored .NET and Playwright dependencies.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $revision = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Unable to identify the staging source' }
    Write-Output "Staging source $revision"
    foreach ($file in Get-ChildItem scripts/staging -Filter '*.mjs') {
        node --check $file.FullName
        if ($LASTEXITCODE) { throw 'Invalid staging driver' }
    }
    & ./scripts/build-staging.ps1
    node scripts/staging/run.mjs
    if ($LASTEXITCODE) { throw 'Private staging validation failed' }
} finally { Pop-Location }
