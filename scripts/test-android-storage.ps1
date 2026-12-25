# CI only. The integration test VM service extensions require DDS.
$ErrorActionPreference = 'Stop'
if ($env:CI -ne 'true' -or -not $IsLinux) { throw 'Expected the disposable Android CI runner.' }
for ($attempt = 1; $attempt -le 2; $attempt++) {
    $ddsFailed = $false
    $started = $false
    & flutter test integration_test/platform_storage_test.dart -d emulator-5580 2>&1 | ForEach-Object {
        if ([string]$_ -match 'Failed to start Dart Development Service') { $ddsFailed = $true }
        if ([string]$_ -match 'platform vault restores|[1-9][0-9]* tests? passed|EXCEPTION CAUGHT BY FLUTTER TEST') { $started = $true }
        Write-Output $_
    }
    $result = $LASTEXITCODE
    if ($result -eq 0 -or $started -or !$ddsFailed -or $attempt -eq 2) { exit $result }
    Write-Output 'Retrying DDS startup before the storage test.'
    Start-Sleep -Seconds 3
}
