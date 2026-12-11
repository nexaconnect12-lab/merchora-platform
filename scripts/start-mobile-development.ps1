param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
Set-Location $repoPath
if (-not (Test-Path '.artifacts/development/https.json')) { throw 'Prepare the reviewed mobile HTTPS environment first.' }
$logPath = Join-Path $repoPath '.artifacts/development'
$buildPath = Join-Path $repoPath '.artifacts/development-build'
if (-not $NoBuild -and -not (Get-NetTCPConnection -State Listen -LocalPort 5000,5100 -ErrorAction SilentlyContinue)) {
    dotnet build Merchora.slnx --artifacts-path $buildPath -c Release -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Development build failed.' }
}
$settings = @{}
foreach ($line in Get-Content 'infrastructure/.env') { if ($line -match '^([A-Z_]+)=(.*)$') { $settings[$Matches[1]] = $Matches[2] } }
$connection = [System.Data.Common.DbConnectionStringBuilder]::new()
$connection['Host']='127.0.0.1'; $connection['Database']='merchora'; $connection['Username']='merchora'; $connection['Password']=$settings['PLATFORM_DB_PASSWORD']
$paths = @{
    api=(Join-Path $buildPath 'bin/Merchora.Api/release/Merchora.Api.dll')
    gateway=(Join-Path $buildPath 'bin/Merchora.Gateway/release/Merchora.Gateway.dll')
}
function Start-OwnedProcess([string]$Name, [string]$File, [string[]]$Arguments, [string]$Working, [int]$Port, [hashtable]$Environment) {
    $record = Join-Path $logPath ($Name+'.json')
    $listener = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue
    if ($listener) {
        if (-not (Test-Path $record)) { throw "Port $Port is occupied by an unowned process." }
        $saved = Get-Content $record -Raw | ConvertFrom-Json
        $actual = Get-CimInstance Win32_Process -Filter "ProcessId=$($saved.processId)"
        if (-not $actual -or $listener.OwningProcess -notcontains $saved.processId -or $actual.CreationDate.ToUniversalTime().Ticks -ne ([DateTime]$saved.created).ToUniversalTime().Ticks -or
            -not $actual.CommandLine.Contains($Arguments[0])) { throw "Port $Port ownership does not match the development record." }
        Write-Output "Owned $Name is already listening on loopback port $Port."; return
    }
    $previous = @{}
    try {
        foreach ($key in $Environment.Keys) { $previous[$key]=[Environment]::GetEnvironmentVariable($key,'Process'); [Environment]::SetEnvironmentVariable($key,[string]$Environment[$key],'Process') }
        $process = Start-Process $File -ArgumentList $Arguments -WorkingDirectory $Working -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $logPath ($Name+'.stdout.log')) -RedirectStandardError (Join-Path $logPath ($Name+'.stderr.log'))
        $deadline = [DateTime]::UtcNow.AddSeconds(45)
        while ([DateTime]::UtcNow -lt $deadline) {
            $process.Refresh()
            if ($process.HasExited) { throw "Owned $Name exited during startup. Private diagnostics remain in ignored logs." }
            if (Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $process.Id) { break }
            Start-Sleep -Milliseconds 250
        }
        if (-not (Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $process.Id)) { throw "Owned $Name did not start within its deadline." }
        $actual = Get-CimInstance Win32_Process -Filter "ProcessId=$($process.Id)"
        @{processId=$process.Id;created=$actual.CreationDate.ToUniversalTime().ToString('O')} | ConvertTo-Json | Set-Content $record
        Write-Output "Started owned $Name on loopback port $Port."
    } finally { foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key],'Process') } }
}
Start-OwnedProcess 'tls' 'node' @('scripts/mobile-development.mjs','serve') $repoPath 8443 @{}
Start-OwnedProcess 'api' 'dotnet' @($paths.api) (Join-Path $repoPath 'services/platform/Merchora.Api') 5100 @{
    ASPNETCORE_ENVIRONMENT='Development'; ASPNETCORE_URLS='http://127.0.0.1:5100'; ConnectionStrings__Platform=$connection.ConnectionString
    Identity__Authority='https://localhost:8443/realms/merchora'; Identity__DevelopmentMetadataAddress='http://localhost:8080/realms/merchora/.well-known/openid-configuration'; Logging__LogLevel__Default='Warning'
}
Start-OwnedProcess 'gateway' 'dotnet' @($paths.gateway) (Join-Path $repoPath 'services/api-gateway/Merchora.Gateway') 5000 @{
    ASPNETCORE_ENVIRONMENT='Development'; ASPNETCORE_URLS='http://127.0.0.1:5000'; Logging__LogLevel__Default='Warning'
}
node scripts/mobile-development.mjs verify
if ($LASTEXITCODE -ne 0) { throw 'Development HTTPS verification failed.' }
$webListener = Get-NetTCPConnection -State Listen -LocalPort 3000 -ErrorAction SilentlyContinue
if (-not $webListener) { & (Join-Path $PSScriptRoot 'start-seller-web.ps1') }
else {
    $webRecord = Join-Path $repoPath '.artifacts/seller-web/process.json'
    if (-not (Test-Path $webRecord)) { throw 'Port 3000 is occupied without a verified Seller web process record.' }
    $saved = Get-Content $webRecord -Raw | ConvertFrom-Json
    $actual = Get-CimInstance Win32_Process -Filter "ProcessId=$($saved.processId)"
    if (-not $actual -or $saved.repo -ne $repoPath -or $webListener.OwningProcess -notcontains $saved.processId -or
        $actual.CreationDate.ToUniversalTime().Ticks -ne ([DateTime]$saved.created).ToUniversalTime().Ticks -or
        -not $actual.CommandLine.Contains('node_modules/next/dist/bin/next')) { throw 'Seller web listener ownership does not match.' }
}
