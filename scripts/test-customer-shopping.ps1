param([switch]$Sqlite)
# Requires the local test-live prerequisites, cached live artifacts and Flutter packages.
$ErrorActionPreference='Stop'
$run=[Guid]::NewGuid().ToString('N')
$file=Join-Path ([IO.Path]::GetTempPath()) "merchora-shopping-$run.json"
$metrics=Join-Path ([IO.Path]::GetTempPath()) "merchora-load-$run.json"
$old=$env:MERCHORA_SHOPPING_CONTRACT,$env:FLUTTER_SUPPRESS_ANALYTICS,$env:DOTNET_CLI_TELEMETRY_OPTOUT
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:MERCHORA_SHOPPING_CONTRACT=$run
    $env:FLUTTER_SUPPRESS_ANALYTICS='true'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    if($Sqlite){
        dotnet test tests/Merchora.Tests -c Release --no-restore --filter 'FullyQualifiedName~AuthenticatedOrdersPersistAfterHostRestartAndFollowSellerStatus'
    }else{
        dotnet build Merchora.slnx --artifacts-path .artifacts/live -c Release --no-restore -m:1 --verbosity quiet
        if($LASTEXITCODE){throw 'Live build failed'}
        & "$PSScriptRoot/test-live.ps1" -NoBuild -Filter 'FullyQualifiedName~CustomerShoppingTests'
    }
    if($LASTEXITCODE -or !(Test-Path -LiteralPath $file)){throw 'Missing generated API contract'}
    if(!$Sqlite){
        Write-Output "Commerce performance $(Get-Content -Raw -LiteralPath $metrics)"
    }
    Set-Location apps/customer-mobile
    flutter analyze --no-pub
    if($LASTEXITCODE){throw 'Flutter analysis failed'}
    flutter test --no-pub --concurrency=1 --reporter expanded
    if($LASTEXITCODE){throw 'Flutter contract or regression failed'}
} finally {
    $env:MERCHORA_SHOPPING_CONTRACT,$env:FLUTTER_SUPPRESS_ANALYTICS,$env:DOTNET_CLI_TELEMETRY_OPTOUT=$old
    Pop-Location
    if(Test-Path -LiteralPath $metrics){Remove-Item -LiteralPath $metrics}
    if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}
}
