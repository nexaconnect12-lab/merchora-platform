$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
$webPath = Join-Path $repoPath 'apps/seller-web'
if (-not (Test-Path (Join-Path $webPath '.env.local')) -or -not (Test-Path (Join-Path $webPath '.next/BUILD_ID'))) { throw 'Configure the ignored seller web settings and build the app first.' }
if (Get-NetTCPConnection -State Listen -LocalPort 3000 -ErrorAction SilentlyContinue) { throw 'Port 3000 is already in use.' }
$logPath = Join-Path $repoPath '.artifacts/seller-web'
$null = New-Item -ItemType Directory -Path $logPath -Force
$previousTelemetry = $env:NEXT_TELEMETRY_DISABLED
$previousCertificate = $env:NODE_EXTRA_CA_CERTS
try {
 $env:NEXT_TELEMETRY_DISABLED = '1'
 if (Test-Path (Join-Path $repoPath '.artifacts/development/https.json')) { $env:NODE_EXTRA_CA_CERTS = Join-Path $repoPath '.artifacts/development-tls/ca.pem' }
 $process = Start-Process node -ArgumentList @('node_modules/next/dist/bin/next','start','--hostname','127.0.0.1','--port','3000') -WorkingDirectory $webPath -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logPath 'web.stdout.log') -RedirectStandardError (Join-Path $logPath 'web.stderr.log') -PassThru
 $actual = Get-CimInstance Win32_Process -Filter "ProcessId=$($process.Id)"
 @{ processId=$process.Id; created=$actual.CreationDate.ToUniversalTime().ToString('O'); repo=$repoPath } | ConvertTo-Json | Set-Content (Join-Path $logPath 'process.json')
 Write-Output "Seller web started on http://127.0.0.1:3000 (PID $($process.Id))."
} finally { $env:NEXT_TELEMETRY_DISABLED = $previousTelemetry; $env:NODE_EXTRA_CA_CERTS = $previousCertificate }
