# Internal driver: disposable fixture credentials arrive only through scoped environment.
param([ValidateSet('discovery','setup')][string]$Scenario = 'discovery')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = if ($IsWindows) { Join-Path $root '.artifacts/toolchains/android-sdk' } else { $env:ANDROID_HOME }
$adb = Join-Path $sdk $(if ($IsWindows) { 'platform-tools/adb.exe' } else { 'platform-tools/adb' })
$flutter = Join-Path $root $(if ($IsWindows) { '.artifacts/toolchains/flutter/bin/flutter.bat' } else { '.artifacts/toolchains/flutter/bin/flutter' })
$device = 'emulator-5580'
$browser = $null
$ownedDevice = $false
$browserLog = Join-Path $root '.artifacts/mobile-browser-phase.log'
$phase = 'owned emulator preflight'
try {
    if (-not $IsWindows -and (-not $IsLinux -or $env:CI -ne 'true')) { throw 'Expected Windows development or a disposable Linux CI runner.' }
    $name = & $adb -s $device emu avd name
    if ($LASTEXITCODE -ne 0 -or ($name -join '') -notmatch '^merchora-seller-native-api35\s*OK\s*$') { throw 'Expected disposable API 35 test AVD only.' }
    $ownedDevice = $true
    if ((& $adb -s $device shell getprop sys.boot_completed).Trim() -ne '1') { throw 'Emulator has not completed boot.' }
    if ($env:MERCHORA_MOBILE_ISSUER -notmatch '^http://localhost:8080/realms/merchora-integration-[a-f0-9]+$') { throw 'Expected generated fixture issuer.' }
    if ($env:MERCHORA_MOBILE_GATEWAY_PORT -notmatch '^\d{1,5}$') { throw 'Invalid fixture port.' }
    if ($IsWindows) { $env:JAVA_HOME = 'C:/Program Files/Android/Android Studio/jbr' }
    $env:ANDROID_HOME = $sdk
    $env:ANDROID_SDK_ROOT = $sdk
    $env:PUB_CACHE = Join-Path $root '.artifacts/toolchains/pub-cache'
    $env:GRADLE_USER_HOME = Join-Path $root '.artifacts/toolchains/gradle'
    $env:FLUTTER_SUPPRESS_ANALYTICS = 'true'
    $env:DART_SUPPRESS_ANALYTICS = 'true'
    $env:CI = 'true'
    & $adb -s $device reverse tcp:8080 tcp:8080 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Generated issuer reverse tunnel failed.' }
    & $adb -s $device reverse tcp:5000 "tcp:$env:MERCHORA_MOBILE_GATEWAY_PORT" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Generated API reverse tunnel failed.' }
    & $adb -s $device forward tcp:9223 localabstract:chrome_devtools_remote | Out-Null
    $phase = 'ready Chrome and emulator storage preflight'
    & $adb -s $device shell mkdir -p /sdcard/Android
    if ($LASTEXITCODE -ne 0) { throw 'Emulator shared storage is unavailable.' }
    # Only this named, disposable AVD is prepared; no personal browser/account is touched.
    & $adb -s $device shell am force-stop com.android.chrome | Out-Null
    & $adb -s $device shell am set-debug-app --persistent com.android.chrome | Out-Null
    & $adb -s $device shell 'echo chrome --no-first-run --disable-fre --no-default-browser-check --remote-debugging-socket-name=chrome_devtools_remote > /data/local/tmp/chrome-command-line'
    & $adb -s $device shell am start -a android.intent.action.VIEW -d about:blank com.android.chrome | Out-Null
    $chromeReady = $false
    $deadline = [DateTime]::UtcNow.AddSeconds(40)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $chrome = Invoke-RestMethod http://127.0.0.1:9223/json/version -TimeoutSec 2
            if ($chrome.Browser -match '^Chrome/') { $chromeReady = $true; break }
        } catch {}
        Start-Sleep -Milliseconds 500
    }
    if (-not $chromeReady) { throw 'Disposable Chrome CDP is unavailable.' }
    $phase = 'browser companion preflight'
    Push-Location (Join-Path $root 'apps/seller-web')
    try {
        node tests/check-mobile-browser.mjs
        if ($LASTEXITCODE -ne 0) { throw 'Browser companion preflight failed.' }
    } finally { Pop-Location }
    $phase = 'browser driver'
    $env:MERCHORA_MOBILE_SCENARIO = $Scenario
    $env:MERCHORA_MOBILE_CDP_PORT = '9223'
    $browserOptions = @{ FilePath='node'; ArgumentList=@('tests/mobile-browser.mjs'); WorkingDirectory=(Join-Path $root 'apps/seller-web'); PassThru=$true; RedirectStandardOutput=$browserLog }
    if ($IsWindows) { $browserOptions.WindowStyle = 'Hidden' }
    $browser = Start-Process @browserOptions
    $env:MERCHORA_MOBILE_PASSWORD = $null
    $phase = 'Flutter native integration test'
    $buildFailure = $null
    Push-Location (Join-Path $root 'apps/seller-mobile')
    try {
        # Never write raw plugin/provider diagnostics, credentials or callback URLs to test output.
        $testFile = if ($Scenario -eq 'setup') { 'integration_test/native_setup_test.dart' } else { 'integration_test/native_session_test.dart' }
        $defines = @("--dart-define=MERCHORA_ISSUER=$env:MERCHORA_MOBILE_ISSUER", '--dart-define=MERCHORA_API=http://127.0.0.1:5000', '--dart-define=MERCHORA_ALLOW_LOCAL_HTTP=true')
        if ($Scenario -eq 'setup') {
            foreach ($name in @('MERCHORA_SETUP_FOREIGN_TENANT','MERCHORA_SETUP_FOREIGN_STORE')) {
                $value = [Environment]::GetEnvironmentVariable($name,'Process')
                if ($value -notmatch '^[a-f0-9]{8}-([a-f0-9]{4}-){3}[a-f0-9]{12}$') { throw 'Expected generated setup fixture identifier.' }
                $defines += "--dart-define=$name=$value"
            }
        }
        for ($attempt = 1; $attempt -le 2; $attempt++) {
            $ddsFailed = $false
            & $flutter test $testFile -d $device @defines 2>&1 | ForEach-Object {
                if ([string]$_ -match 'Failed to start Dart Development Service') { $ddsFailed = $true }
                if ($phase -eq 'Flutter native integration test' -and [string]$_ -match 'ConnectException|Connection timed out|Network is unreachable|UnknownHostException') { $buildFailure = 'network-failure' }
                elseif ($phase -eq 'Flutter native integration test' -and -not $buildFailure -and [string]$_ -match 'Gradle task .+failed|assembleDebug failed') { $buildFailure = 'build-failure' }
                $safePhase = [regex]::Match([string]$_, 'MOBILE_NATIVE_PHASE: (start|sign-in|discovery|pagination|secure-restore|provider-logout)\b')
                if ($safePhase.Success) {
                    $phase = $safePhase.Value
                    Write-Output "Mobile native phase: $phase"
                }
                $setupPhase = [regex]::Match([string]$_, 'MOBILE_SETUP_PHASE: (start|sign-in|account|business|slug-conflict|store|isolation|settings|settings-conflict|secure-restore|provider-logout|signed-out-relaunch|complete)\b')
                if ($setupPhase.Success) { $phase=$setupPhase.Value; Write-Output "Mobile native phase: $phase" }
                $setupLocation = [regex]::Match([string]$_, 'native_setup_test\.dart:(\d+):\d+')
                if ($setupLocation.Success) { Write-Output "Mobile native phase: MOBILE_SETUP_LOCATION: line=$($setupLocation.Groups[1].Value)" }
                $setupResult = [regex]::Match([string]$_, 'MOBILE_SETUP_STORE_RESULT: signedIn=[01] ready=[01] review=[01] receipt=[01] name=[01] slug=[01] message=[0-6]')
                if ($setupResult.Success) { Write-Output "Mobile native phase: $($setupResult.Value)" }
                $authResult = [regex]::Match([string]$_, 'MOBILE_AUTH_RESULT: (waiting|cancelled|token-returned|discovery_failed|authorize_and_exchange_code_failed|authorize_failed|token_failed|no_browser_available|null_intent|null_activity|platform-failure|provider-failure|api-session-rejected)\b')
                if ($authResult.Success) { Write-Output "Mobile native phase: $($authResult.Value)" }
            }
            $testExit = $LASTEXITCODE
            if ($testExit -eq 0 -or !$ddsFailed -or $attempt -eq 2 -or $buildFailure -or
                $phase -ne 'Flutter native integration test' -or $browser.HasExited) { break }
            $events = @(Get-Content -LiteralPath $browserLog)
            if ($events | Where-Object { $_ -notmatch '^MOBILE_BROWSER_PHASE: (waiting-for-browser|connected)$' }) { break }
            Write-Output 'Retrying DDS startup before native interaction.'
            Start-Sleep -Seconds 3
        }
        if ($testExit -ne 0 -and $buildFailure) { Write-Output "Mobile native phase: MOBILE_BUILD_RESULT: $buildFailure" }
    } finally { Pop-Location }
    if ($testExit -eq 0) { $browser.WaitForExit(10000) | Out-Null }
    if ($testExit -ne 0 -or -not $browser.HasExited -or $browser.ExitCode -ne 0) {
        # Fixed test descriptions can be inspected without serializing exception contents.
        throw 'Native integration assertion failed.'
    }
    if ($Scenario -eq 'setup') {
        $events = @(Get-Content -LiteralPath $browserLog)
        if (@($events | Where-Object { $_ -eq 'MOBILE_BROWSER_PHASE: credentials-submitted' }).Count -ne 1 -or
            @($events | Where-Object { $_ -eq 'MOBILE_BROWSER_PHASE: logout-submitted' }).Count -ne 1 -or $phase -ne 'MOBILE_SETUP_PHASE: complete') {
            throw 'Setup scenario did not prove single login, logout and completion.'
        }
    }
    Write-Output 'Mobile native checks passed'
} catch {
    Write-Output "Mobile native phase: $phase"
    exit 1
} finally {
    $env:MERCHORA_MOBILE_PASSWORD = $null
    if ($browser -and -not $browser.HasExited) { Stop-Process -Id $browser.Id -Force }
    if ($browser -and (Test-Path -LiteralPath $browserLog)) {
        foreach ($line in Get-Content -LiteralPath $browserLog) {
            if ($line -match '^MOBILE_BROWSER_PHASE: (waiting-for-browser|connected|fixture-unavailable|login-visible|request-(pkce|redirect|client|state|nonce)-invalid|pkce-checked|form-submit-attempted|form-interaction-failed|credentials-submitted|logout-visible|logout-submitted)$') {
                Write-Output "Mobile native phase: $line"
            }
        }
    }
    if ($ownedDevice) {
        & $adb -s $device reverse --remove tcp:8080 2>$null | Out-Null
        & $adb -s $device reverse --remove tcp:5000 2>$null | Out-Null
        & $adb -s $device forward --remove tcp:9223 2>$null | Out-Null
        & $adb -s $device shell am clear-debug-app 2>$null | Out-Null
    }
}
