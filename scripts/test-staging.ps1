param([switch]$Extended,[switch]$Sustained,[switch]$Scale)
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
    if (-not $IsWindows) { throw 'Windows DPAPI is required for local backup retention.' }
    node --test scripts/staging/*.test.mjs
    if ($LASTEXITCODE) { throw 'Operations tests failed' }
    & ./scripts/build-staging.ps1
    if (($Sustained -and $Extended) -or ($Scale -and ($Sustained -or $Extended))) { throw 'Choose one load profile' }
    if ($Scale) { node scripts/staging/run.mjs --scale }
    elseif ($Sustained) { node scripts/staging/run.mjs --sustained }
    elseif ($Extended) { node scripts/staging/run.mjs --extended }
    else { node scripts/staging/run.mjs }
    if ($LASTEXITCODE) { throw 'Private staging validation failed' }
    node scripts/staging/vault.mjs
    if ($LASTEXITCODE) { throw 'Retained backup verification failed' }
    node scripts/staging/cold-restore.mjs
    if ($LASTEXITCODE) { throw 'Cold recovery failed' }
} finally { Pop-Location }
