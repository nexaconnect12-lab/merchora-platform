$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    foreach($project in @('services/platform/Merchora.Api','services/api-gateway/Merchora.Gateway')){
        $name=Split-Path $project -Leaf
        dotnet publish $project -c Release --no-restore -p:UseAppHost=false -o ".artifacts/staging/$name"
        if($LASTEXITCODE){throw 'Staging publish failed'}
    }
    dotnet ef migrations script --project services/platform/Merchora.Infrastructure --configuration Release --no-build --output .artifacts/staging/schema.sql
    if($LASTEXITCODE){throw 'Migration generation failed'}
} finally {Pop-Location}
