# Studio includes isolated portrait, overlay and privacy acceptance.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/test-phase14.ps1"
if ($LASTEXITCODE) { throw 'Accessory try-on acceptance failed' }
Write-Output 'Phase 17 private accessory try-on checks passed.'
