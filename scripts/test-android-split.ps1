param([string]$Device='emulator-5554',[switch]$NoBuild)
$ErrorActionPreference='Stop'
if($Device -notmatch '^emulator-[0-9]+$'){throw 'Dedicated emulator required'}
$package='dev.merchora.customer'
function Invoke-SplitAdb {
    & adb -s $Device @args
    if($LASTEXITCODE){throw 'Android command failed'}
}
if((Invoke-SplitAdb shell getprop ro.kernel.qemu).Trim() -ne '1'){throw 'Emulator required'}
if((Invoke-SplitAdb shell getprop sys.boot_completed) -ne '1'){throw 'Wait for boot completion'}
if(Get-NetTCPConnection -LocalPort 15884 -State Listen -ErrorAction SilentlyContinue){throw 'Fixture port busy'}
if((Invoke-SplitAdb shell pm list packages $package) -contains "package:$package"){throw 'Use a fresh emulator without Customer installed'}
if((Invoke-SplitAdb reverse --list) -match 'tcp:15884'){throw 'Reverse port already used'}
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
$installed=$false
$mapped=$false
try{
    if(Get-NetTCPConnection -LocalPort 15921 -State Listen -ErrorAction SilentlyContinue){throw 'Seller port busy'}
    # Avoid replacing the running manual Seller server's .next files or loading its .env.local.
    $seller=Join-Path $root '.artifacts/split-seller'
    if(!$NoBuild){
        $null=New-Item -ItemType Directory -Path $seller -Force
        foreach($name in 'app','lib','tests','public'){
            Copy-Item -LiteralPath "apps/seller-web/$name" -Destination $seller -Recurse -Force
        }
        foreach($name in 'package.json','next.config.ts','tsconfig.json','proxy.ts','prepare-ocr.mjs'){
            Copy-Item -LiteralPath "apps/seller-web/$name" -Destination $seller -Force
        }
        $dependencies=Join-Path $seller 'node_modules'
        if(!(Test-Path -LiteralPath $dependencies)){
            $null=New-Item -ItemType Junction -Path $dependencies -Target (Resolve-Path apps/seller-web/node_modules).Path
        }
        Push-Location $seller
        try{
            npm run build
            if($LASTEXITCODE){throw 'Seller build failed'}
        }finally{Pop-Location}
        Push-Location apps/customer-mobile
        try{
            flutter build apk --debug --no-pub -t integration_test/split_test.dart
            if($LASTEXITCODE){throw 'Flutter build failed'}
        }finally{Pop-Location}
        dotnet build Merchora.slnx --artifacts-path .artifacts/live -c Release --no-restore -m:1 --verbosity quiet
        if($LASTEXITCODE){throw 'Test build failed'}
    }
    Invoke-SplitAdb install -t apps/customer-mobile/build/app/outputs/flutter-apk/app-debug.apk
    $installed=$true
    $token=[guid]::NewGuid().ToString()
    $bootstrap=[guid]::NewGuid().ToString()
    $bootstrap | adb -s $Device shell run-as $package tee cache/fixture | Out-Null
    if($LASTEXITCODE){throw 'Private Customer provisioning failed'}
    $job=Start-Job -ArgumentList $root,$token,$bootstrap -ScriptBlock {
        param($root,$token,$bootstrap)
        $env:MERCHORA_BUYER_FIXTURE=$bootstrap
        $env:MERCHORA_SELLER_FIXTURE=$token
        Set-Location $root
        $env:MERCHORA_SPLIT_ANDROID='1'
        & ./scripts/test-live.ps1 -NoBuild -Filter 'FullyQualifiedName~AndroidSplitFixture' 2>&1 | ForEach-Object {Write-Output "$_"}
        if($LASTEXITCODE){throw 'Fixture failed'}
    }
    function Wait-SplitState([string]$state){
        foreach($i in 1..125){
            if($job.State -ne 'Running'){Receive-Job $job;throw 'Fixture stopped'}
            try{if((Invoke-RestMethod http://127.0.0.1:15884/status -TimeoutSec 1) -eq $state){return}}catch{}
            Start-Sleep -Seconds 1
        }
        throw "Timeout waiting for $state"
    }
    Wait-SplitState ready
    Invoke-SplitAdb reverse tcp:15884 tcp:15884
    $mapped=$true
    Invoke-SplitAdb shell am start -W -n "$package/.MainActivity"
    Wait-SplitState placed
    Write-Output 'Partial cancellation verified. Restarting Customer.'
    Invoke-SplitAdb shell am force-stop $package
    Invoke-SplitAdb shell am start -W -n "$package/.MainActivity"
    Wait-SplitState shipping
    Push-Location $seller
    $prior=$env:MERCHORA_SELLER_FIXTURE
    try{
        $env:MERCHORA_SELLER_FIXTURE=$token
        node tests/fulfillment-live.mjs
        if($LASTEXITCODE){throw 'Seller browser acceptance failed'}
    }finally{
        $env:MERCHORA_SELLER_FIXTURE=$prior
        Pop-Location
    }
    Wait-SplitState paid
    Write-Output 'Payment, shipment and return verified. Restarting Customer.'
    Invoke-SplitAdb shell am force-stop $package
    Invoke-SplitAdb shell am start -W -n "$package/.MainActivity"
    if(!(Wait-Job $job -Timeout 125)){throw 'Recovery timeout'}
    Receive-Job $job
    if($job.State -ne 'Completed'){throw 'Android acceptance failed'}
}finally{
    if($mapped){Invoke-SplitAdb reverse --remove tcp:15884}
    if($installed){Invoke-SplitAdb uninstall $package}
    if($job){Stop-Job $job;Remove-Job $job}
    Pop-Location
}
