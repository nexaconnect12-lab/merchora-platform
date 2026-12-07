$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed' }
dotnet restore Merchora.slnx -m:1
if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
dotnet build Merchora.slnx -c Release --no-restore -m:1
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
dotnet test Merchora.slnx -c Release --no-build -m:1 --filter 'Category!=Live'
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
if ($LASTEXITCODE -ne 0) { throw 'Migration model check failed' }
docker compose --env-file infrastructure/.env.example -f infrastructure/compose.yml config --quiet
if ($LASTEXITCODE -ne 0) { throw 'Compose configuration failed' }
