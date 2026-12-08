# Internal driver: disposable fixture credentials arrive only through scoped environment.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = Join-Path $root '.artifacts/toolchains/android-sdk'
$adb = Join-Path $sdk 'platform-tools/adb.exe'
$flutter = Join-Path $root '.artifacts/toolchains/flutter/bin/flutter.bat'
$device = 'emulator-5580'
$browser = $null
$phase = 'owned emulator preflight'
try {
    if (-not $IsWindows) { throw 'This local native driver currently requires Windows.' }
    $name = & $adb -s $device emu avd name
    if ($LASTEXITCODE -ne 0 -or ($name -join '') -notmatch '^merchora-seller-test\s*OK\s*$') { throw 'Expected disposable test AVD only.' }
    if ((& $adb -s $device shell getprop sys.boot_completed).Trim() -ne '1') { throw 'Emulator has not completed boot.' }
    if ($env:MERCHORA_MOBILE_ISSUER -notmatch '^http://localhost:8080/realms/merchora-integration-[a-f0-9]+$') { throw 'Expected generated fixture issuer.' }
    if ($env:MERCHORA_MOBILE_GATEWAY_PORT -notmatch '^\d{1,5}$') { throw 'Invalid fixture port.' }
    $env:JAVA_HOME = 'C:/Program Files/Android/Android Studio/jbr'
    $env:ANDROID_HOME = $sdk
    $env:ANDROID_SDK_ROOT = $sdk
    $env:PUB_CACHE = Join-Path $root '.artifacts/toolchains/pub-cache'
    $env:GRADLE_USER_HOME = Join-Path $root '.artifacts/toolchains/gradle'
    $env:FLUTTER_SUPPRESS_ANALYTICS = 'true'
    $env:DART_SUPPRESS_ANALYTICS = 'true'
    $env:CI = 'true'
    & $adb -s $device reverse tcp:8080 tcp:8080 | Out-Null
    & $adb -s $device reverse tcp:5000 "tcp:$env:MERCHORA_MOBILE_GATEWAY_PORT" | Out-Null
    & $adb -s $device forward tcp:9223 localabstract:chrome_devtools_remote | Out-Null
    $phase = 'ready Chrome and emulator storage preflight'
    & $adb -s $device shell test -d /sdcard/Android
    if ($LASTEXITCODE -ne 0) { throw 'Emulator shared storage is unavailable.' }
    $chrome = Invoke-RestMethod http://127.0.0.1:9223/json/version -TimeoutSec 3
    if ($chrome.Browser -notmatch '^Chrome/') { throw 'Open Chrome and finish first-run on the disposable AVD.' }
    $phase = 'browser driver'
    $browser = Start-Process node -ArgumentList @('tests/mobile-browser.mjs') -WorkingDirectory (Join-Path $root 'apps/seller-web') -WindowStyle Hidden -PassThru
    $env:MERCHORA_MOBILE_PASSWORD = $null
    $phase = 'Flutter native integration test'
    Push-Location (Join-Path $root 'apps/seller-mobile')
    try {
        # Never write raw plugin/provider diagnostics, credentials or callback URLs to test output.
        $result = & $flutter test integration_test/native_session_test.dart -d $device "--dart-define=MERCHORA_ISSUER=$env:MERCHORA_MOBILE_ISSUER" '--dart-define=MERCHORA_API=http://127.0.0.1:5000' '--dart-define=MERCHORA_ALLOW_LOCAL_HTTP=true' 2>&1
        $testExit = $LASTEXITCODE
    } finally { Pop-Location }
    foreach ($entry in $result) {
        $safePhase = [regex]::Match([string]$entry, 'MOBILE_NATIVE_PHASE: (start|sign-in|discovery|pagination|secure-restore|provider-logout)\b')
        if ($safePhase.Success) { $phase = $safePhase.Value }
    }
    if ($testExit -eq 0) { $browser.WaitForExit(10000) | Out-Null }
    if ($testExit -ne 0 -or -not $browser.HasExited -or $browser.ExitCode -ne 0) {
        # Fixed test descriptions can be inspected without serializing exception contents.
        throw 'Native integration assertion failed.'
    }
    Write-Output 'Mobile native checks passed'
} catch {
    Write-Output "Mobile native phase: $phase"
    exit 1
} finally {
    $env:MERCHORA_MOBILE_PASSWORD = $null
    if ($browser -and -not $browser.HasExited) { Stop-Process -Id $browser.Id -Force }
    & $adb -s $device reverse --remove tcp:8080 2>$null | Out-Null
    & $adb -s $device reverse --remove tcp:5000 2>$null | Out-Null
    & $adb -s $device forward --remove tcp:9223 2>$null | Out-Null
}
