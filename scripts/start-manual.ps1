#Requires -Version 7
param([switch]$Accounts,[switch]$WebOnly,[switch]$Verify,[switch]$Rebuild)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$prior=$env:FLUTTER_SUPPRESS_ANALYTICS,$env:NEXT_TELEMETRY_DISABLED
$started=$false
$device='emulator-5562'
$name='MerchoraManual14'
try {
    if($Accounts){
        node scripts/staging/manual.mjs --accounts
        if($LASTEXITCODE){throw 'No saved local account profile'}
        return
    }
    $lock=[IO.File]::Open((Join-Path $env:TEMP 'merchora-manual14.lock'),'OpenOrCreate','ReadWrite','None')
    $env:FLUTTER_SUPPRESS_ANALYTICS='true'
    $env:NEXT_TELEMETRY_DISABLED='1'
    $endpoint=if($env:DOCKER_HOST){$env:DOCKER_HOST}else{docker context inspect --format '{{.Endpoints.docker.Host}}'}
    if($endpoint -notmatch '^npipe:/*\./pipe/'){throw 'Use a local Windows Docker Desktop context'}
    docker info --format '{{.ServerVersion}}'
    if($LASTEXITCODE){throw 'Start Docker Desktop'}
    if(Get-NetTCPConnection -State Listen -LocalPort 443,15885,15886 -ErrorAction SilentlyContinue){throw 'Manual testing ports busy'}
    if($Rebuild -or !(Test-Path .artifacts/staging/schema.sql) -or !(Test-Path .artifacts/staging/Merchora.Api/Merchora.Api.dll) -or !(Test-Path .artifacts/staging/Merchora.Gateway/Merchora.Gateway.dll)){
        & ./scripts/build-staging.ps1
        if($LASTEXITCODE){throw 'API build failed'}
    }
    if($Rebuild -or !(Test-Path apps/seller-web/.next/BUILD_ID)){
        Push-Location apps/seller-web
        try {
            npm run build
            if($LASTEXITCODE){throw 'Seller build failed'}
        } finally {Pop-Location}
    }
    if(!$WebOnly){
        if($Rebuild -or !(Test-Path .artifacts/manual/customer.apk)){
            Push-Location apps/customer-mobile
            try {
                flutter build apk --debug --no-pub -t integration_test/manual.dart
                if($LASTEXITCODE){throw 'Manual APK build failed'}
                New-Item -ItemType Directory -Force ../../.artifacts/manual | Out-Null
                Copy-Item -LiteralPath build/app/outputs/flutter-apk/app-debug.apk -Destination ../../.artifacts/manual/customer.apk -Force
            } finally {Pop-Location}
        }
        $sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{'C:\Android\Sdk'}
        $emulator=Join-Path $sdk 'emulator/emulator.exe'
        if((adb devices) -match $device){throw 'Port 5562 in use. Close the manual AVD before restarting.'}
        if(!((& $emulator -list-avds) -contains $name)){
            'no' | & (Join-Path $sdk 'cmdline-tools/latest/bin/avdmanager.bat') create avd -n $name -k 'system-images;android-37.0;google_apis_playstore;x86_64' -d pixel_5
            if($LASTEXITCODE){throw 'Manual AVD creation failed'}
        }
        $params=@{FilePath=$emulator;ArgumentList="-avd $name -no-audio -no-snapshot -port 5562 -memory 2048 -cores 2 -gpu software"}
        if($Verify){$params.WindowStyle='Hidden';$params.ArgumentList+=' -no-window'}
        Start-Process @params
        $started=$true
        foreach($i in 1..160){
            if((adb -s $device shell getprop sys.boot_completed 2>$null) -eq '1'){break}
            Start-Sleep -Seconds 2
        }
        if((adb -s $device shell getprop sys.boot_completed) -ne '1'){throw 'Android boot timeout'}
    }
    $options=@($device)
    if($WebOnly){$options=@('--web-only')}
    if($Verify){$options+='--verify'}
    node scripts/staging/manual.mjs @options
    if($LASTEXITCODE){throw 'Manual environment stopped with an error'}
} finally {
    if($started -and ((adb -s $device emu avd name 2>$null | Select-Object -First 1) -eq $name)){
        adb -s $device emu kill | Out-Null
    }
    if($lock){$lock.Dispose()}
    $env:FLUTTER_SUPPRESS_ANALYTICS,$env:NEXT_TELEMETRY_DISABLED=$prior
    Pop-Location
}
