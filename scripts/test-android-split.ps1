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
    if(!$NoBuild){
        Push-Location apps/customer-mobile
        try{
            flutter build apk --debug --no-pub -t integration_test/split_test.dart
            if($LASTEXITCODE){throw 'Flutter build failed'}
        }finally{Pop-Location}
        dotnet build tests/Merchora.Tests -c Release --no-restore --verbosity quiet
        if($LASTEXITCODE){throw 'Test build failed'}
    }
    Invoke-SplitAdb install -t apps/customer-mobile/build/app/outputs/flutter-apk/app-debug.apk
    $installed=$true
    $job=Start-Job -ArgumentList $root -ScriptBlock {
        param($root)
        Set-Location $root
        $env:MERCHORA_SPLIT_ANDROID='1'
        dotnet test tests/Merchora.Tests -c Release --no-build --filter FullyQualifiedName~AndroidSplitFixture --verbosity quiet
        if($LASTEXITCODE){throw 'Fixture failed'}
    }
    function Wait-SplitState([string]$state){
        foreach($i in 1..80){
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
    Wait-SplitState paid
    Write-Output 'Payment and partial refund verified. Restarting Customer.'
    Invoke-SplitAdb shell am force-stop $package
    Invoke-SplitAdb shell am start -W -n "$package/.MainActivity"
    if(!(Wait-Job $job -Timeout 75)){throw 'Recovery timeout'}
    Receive-Job $job
    if($job.State -ne 'Completed'){throw 'Android acceptance failed'}
}finally{
    if($mapped){Invoke-SplitAdb reverse --remove tcp:15884}
    if($installed){Invoke-SplitAdb uninstall $package}
    if($job){Stop-Job $job;Remove-Job $job}
    Pop-Location
}
