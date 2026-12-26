param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$previous = $env:WEB_TEST_LINK, $env:WEB_TEST_PHASE6
try {
    $env:WEB_TEST_LINK = '1'
    $env:WEB_TEST_PHASE6 = '1'
    & "$PSScriptRoot/test-studio-originals.ps1" -NoBuild:$NoBuild
    if ($LASTEXITCODE) { throw 'Joint acceptance failed' }
} finally {
    $env:WEB_TEST_LINK, $env:WEB_TEST_PHASE6 = $previous
}
