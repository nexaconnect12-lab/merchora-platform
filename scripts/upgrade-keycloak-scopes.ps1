param([switch]$Apply, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
Set-Location $repoPath
git check-ignore --quiet infrastructure/.env
if ($LASTEXITCODE -ne 0 -or -not (Test-Path infrastructure/.env)) { throw 'Configure ignored infrastructure/.env before local identity setup.' }
$settings = @{}
foreach ($line in Get-Content infrastructure/.env) {
    if ($line -match '^([A-Z_]+)=(.*)$') { $settings[$Matches[1]] = $Matches[2] }
}
foreach ($name in @('KEYCLOAK_ADMIN','KEYCLOAK_ADMIN_PASSWORD')) {
    if ([string]::IsNullOrWhiteSpace($settings[$name]) -or $settings[$name].StartsWith('replace-with-')) { throw "Configure private $name before local setup." }
}
$artifactsPath = Join-Path $repoPath '.artifacts/live'
if (-not $NoBuild) {
    dotnet build tools/identity-setup/Merchora.IdentitySetup --artifacts-path $artifactsPath -c Release -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Identity setup build failed.' }
}
$values = @{
    MERCHORA_SETUP_ADMIN = $settings['KEYCLOAK_ADMIN']
    MERCHORA_SETUP_ADMIN_PASSWORD = $settings['KEYCLOAK_ADMIN_PASSWORD']
    MERCHORA_SETUP_TEMPLATE = Join-Path $repoPath 'infrastructure/keycloak/merchora-realm.json'
}
$previous = @{}
try {
    foreach ($name in $values.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $values[$name], 'Process')
    }
    $arguments = @((Join-Path $artifactsPath 'bin/Merchora.IdentitySetup/release/Merchora.IdentitySetup.dll'))
    if ($Apply) { $arguments += '--apply' }
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Local realm scope upgrade failed. Existing settings were not overwritten; review preflight conflicts or partial additive progress.' }
}
finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
}
