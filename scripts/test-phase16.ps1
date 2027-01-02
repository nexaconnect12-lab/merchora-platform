# The Studio suite includes the isolated camera and marker workflow.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/test-phase14.ps1"
if ($LASTEXITCODE) { throw 'Marker AR acceptance failed' }
Write-Output 'Phase 16 private marker AR checks passed.'
