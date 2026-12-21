param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$owner = [Guid]::NewGuid().ToString('N')
$bucket = "studio-$owner"
$server = 'minio/minio:RELEASE.2025-07-23T15-54-02Z'
$mc = 'minio/mc:RELEASE.2025-07-21T05-28-08Z'
$names = @('MINIO_ROOT_USER','MINIO_ROOT_PASSWORD','MC_HOST_fixture','MERCHORA_LIVE_MEDIA_ENDPOINT','MERCHORA_LIVE_MEDIA_BUCKET','MERCHORA_LIVE_MEDIA_ACCESS','MERCHORA_LIVE_MEDIA_SECRET')
$previous = @{}
foreach ($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
$container = $null
try {
    $env:MINIO_ROOT_USER = [Guid]::NewGuid().ToString('N')
    $env:MINIO_ROOT_PASSWORD = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $container = docker run -d --rm --label "studio.owner=$owner" --tmpfs /data:rw,size=128m -p 127.0.0.1::9000 -e MINIO_ROOT_USER -e MINIO_ROOT_PASSWORD $server server /data
    if ($LASTEXITCODE -or $container -notmatch '^[a-f0-9]{64}$') { throw 'Private storage startup failed.' }
    $address = docker port $container 9000/tcp
    if ($LASTEXITCODE -or $address -notmatch '^127\.0\.0\.1:\d+$') { throw 'Expected loopback storage.' }
    $env:MERCHORA_LIVE_MEDIA_ENDPOINT = "http://$address"
    $env:MERCHORA_LIVE_MEDIA_BUCKET = $bucket
    $env:MERCHORA_LIVE_MEDIA_ACCESS = $env:MINIO_ROOT_USER
    $env:MERCHORA_LIVE_MEDIA_SECRET = $env:MINIO_ROOT_PASSWORD
    $env:MC_HOST_fixture = "http://$($env:MINIO_ROOT_USER):$($env:MINIO_ROOT_PASSWORD)@127.0.0.1:9000"
    $env:MINIO_ROOT_USER = $null
    $env:MINIO_ROOT_PASSWORD = $null
    for ($try = 0; $try -lt 30; $try++) {
        try { $null = Invoke-WebRequest "http://$address/minio/health/ready" -TimeoutSec 2; break }
        catch { Start-Sleep -Milliseconds 500 }
    }
    docker run --rm --network "container:$container" -e MC_HOST_fixture $mc mb "fixture/$bucket" *> $null
    if ($LASTEXITCODE) { throw 'Private fixture bucket creation failed.' }
    $env:MC_HOST_fixture = $null
    & "$PSScriptRoot/test-live.ps1" -NoBuild:$NoBuild -Filter 'FullyQualifiedName~SellerWebUsesRealBrowserLoginAndPrivateServerSessions'
} finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name,$previous[$name],'Process') }
    if ($container -match '^[a-f0-9]{64}$') {
        $owned = docker ps -aq --no-trunc --filter "label=studio.owner=$owner"
        if ($LASTEXITCODE -or $owned -ne $container) { throw 'Storage ownership check failed.' }
        $null = docker stop $container
        if ($LASTEXITCODE) { throw 'Fixture shutdown failed.' }
        $remaining = docker ps -aq --no-trunc --filter "label=studio.owner=$owner"
        if ($LASTEXITCODE -or $remaining) { throw 'Storage cleanup incomplete.' }
        Write-Output 'Owned private storage and temporary data removed.'
    }
}
