# Disposable local rehearsal only. No retained backup rotation or external transfer.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    foreach($file in 'identity','stack','unified'){
        node --check "scripts/staging/$file.mjs"
        if($LASTEXITCODE){throw 'Invalid staging driver'}
    }
    node --test scripts/staging/*.test.mjs
    if($LASTEXITCODE){throw 'Operations regression failed'}
    & ./scripts/build-staging.ps1
    if($LASTEXITCODE){throw 'Staging build failed'}
    node scripts/staging/unified.mjs
    if($LASTEXITCODE){throw 'Unified staging failed'}
} finally {Pop-Location}
