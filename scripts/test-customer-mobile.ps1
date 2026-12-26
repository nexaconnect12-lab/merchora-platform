# Generated, disposable Android customer acceptance. Run from PowerShell 7.
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    dotnet build tests/CustomerPreview -v:q
    if($LASTEXITCODE){throw 'Customer test service build failed'}
    Push-Location apps/customer-mobile
    try {
        flutter pub get
        if($LASTEXITCODE){throw 'Customer Flutter dependencies unavailable'}
    } finally { Pop-Location }
    node apps/seller-web/tests/customer-native.mjs
    if($LASTEXITCODE){throw 'Customer Android acceptance failed'}
} finally { Pop-Location }
