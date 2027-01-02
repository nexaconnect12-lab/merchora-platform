param([Parameter(Mandatory)][ValidatePattern('^emulator-[0-9]+$')][string]$Device)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $revision=git rev-parse HEAD
    if($LASTEXITCODE){throw 'Missing revision'}
    $changes=git status --porcelain
    if($LASTEXITCODE){throw 'Cannot check workspace'}
    Write-Output "Stage 10 base $revision, local changes $([bool]$changes)"
    $steps=[ordered]@{
        Recovery={node --test scripts/staging/*.test.mjs}
        Regression={& "$PSScriptRoot/test-platform-acceptance.ps1"}
        PostgreSQL={& "$PSScriptRoot/test-customer-shopping.ps1"}
        AndroidSeller={& "$PSScriptRoot/test-android-split.ps1" -Device $Device}
    }
    foreach($step in $steps.Keys){
        Write-Output "Stage 10 running $step"
        $clock=[Diagnostics.Stopwatch]::StartNew()
        & $steps[$step]
        if($LASTEXITCODE){throw "Failed $step"}
        Write-Output "Stage 10 passed $step in $([math]::Round($clock.Elapsed.TotalSeconds,1)) seconds"
    }
    Write-Output 'Stage 10 private acceptance passed. Phase 9 commercial launch remains on HOLD.'
} finally {Pop-Location}
