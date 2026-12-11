param([ValidateSet('api','gateway','tls','web')][string[]]$Name = @('web','gateway','api','tls'))
$ErrorActionPreference='Stop'
$repoPath=Split-Path $PSScriptRoot -Parent
foreach ($item in $Name) {
    $record=if($item -eq 'web'){Join-Path $repoPath '.artifacts/seller-web/process.json'}else{Join-Path $repoPath ('.artifacts/development/'+$item+'.json')}
    if(-not(Test-Path $record)){continue}
    $saved=Get-Content $record -Raw | ConvertFrom-Json
    $actual=Get-CimInstance Win32_Process -Filter "ProcessId=$($saved.processId)"
    if(-not $actual){continue}
    $expected=switch($item){
        'api'{Join-Path $repoPath '.artifacts/development-build/bin/Merchora.Api/release/Merchora.Api.dll'}
        'gateway'{Join-Path $repoPath '.artifacts/development-build/bin/Merchora.Gateway/release/Merchora.Gateway.dll'}
        'tls'{'scripts/mobile-development.mjs'}
        'web'{'node_modules/next/dist/bin/next'}
    }
    if($actual.CreationDate.ToUniversalTime().Ticks -ne ([DateTime]$saved.created).ToUniversalTime().Ticks -or -not $actual.CommandLine.Contains($expected)){
        throw "Refusing to stop ${item}: saved process ownership no longer matches."
    }
    Stop-Process -Id $saved.processId -Force
    Write-Output "Stopped verified owned $item process."
}
