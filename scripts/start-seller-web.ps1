$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
$webPath = Join-Path $repoPath 'apps/seller-web'
if (-not (Test-Path (Join-Path $webPath '.env.local')) -or -not (Test-Path (Join-Path $webPath '.next/BUILD_ID'))) { throw 'Configure the ignored seller web settings and build the app first.' }
if (Get-NetTCPConnection -State Listen -LocalPort 3000 -ErrorAction SilentlyContinue) { throw 'Port 3000 is already in use.' }
$logPath = Join-Path $repoPath '.artifacts/seller-web'
$null = New-Item -ItemType Directory -Path $logPath -Force
$previousTelemetry = $env:NEXT_TELEMETRY_DISABLED
try {
 $env:NEXT_TELEMETRY_DISABLED = '1'
 $process = Start-Process node -ArgumentList @('node_modules/next/dist/bin/next','start','--hostname','127.0.0.1','--port','3000') -WorkingDirectory $webPath -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logPath 'web.stdout.log') -RedirectStandardError (Join-Path $logPath 'web.stderr.log') -PassThru
 Write-Output "Seller web started on http://127.0.0.1:3000 (PID $($process.Id))."
} finally { $env:NEXT_TELEMETRY_DISABLED = $previousTelemetry }
