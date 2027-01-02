# Run in a fresh pwsh process from a trusted local checkout with restored dependencies.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:CI='true'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:FLUTTER_SUPPRESS_ANALYTICS='true'
    $env:DART_SUPPRESS_ANALYTICS='true'
    $env:NEXT_TELEMETRY_DISABLED='1'
    $env:npm_config_offline='true'
    $env:DOCKER_CONTEXT='desktop-linux'
    if ((docker context inspect desktop-linux --format '{{.Endpoints.docker.Host}}') -ne 'npipe:////./pipe/dockerDesktopLinuxEngine') {
        throw 'Local Docker Desktop required'
    }
    $revision=git rev-parse HEAD
    if ($LASTEXITCODE -or !$revision -or (git status --porcelain)) { throw 'Clean revision required' }
    $dir='.artifacts/security'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $file="$dir/phase9.json"
    $result=[ordered]@{revision=$revision;started=[datetime]::UtcNow;decision='HOLD';local='running'}
    $result | ConvertTo-Json | Set-Content $file
    try {
        & ./scripts/test-release-readiness.ps1
        if ($LASTEXITCODE) { throw 'Readiness failed' }
        & ./scripts/test-security-assessment.ps1
        if ($LASTEXITCODE) { throw 'Internal assessment failed' }
        $checks=@{}
        foreach ($name in 'evidence','coverage','infrastructure') {
            node "scripts/release/$name.mjs"
            if ($LASTEXITCODE -notin 0,2) { throw "$name verifier failed" }
            $checks[$name]=($LASTEXITCODE -eq 0)
        }
        $result.evidence=$checks
        $result.local='passed'
        $result.finished=[datetime]::UtcNow
        $result | ConvertTo-Json | Set-Content "$dir/phase9-input.json"
        node scripts/release/consolidate.mjs
        if ($LASTEXITCODE) { throw 'Evidence reconciliation failed' }
    } catch {
        $result.local='failed'
        $result | ConvertTo-Json | Set-Content $file
        throw
    }
    $global:LASTEXITCODE=0
} finally { Pop-Location }
