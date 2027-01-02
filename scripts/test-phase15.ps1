# Reuse the complete Studio, Seller regression and launch assessment runner.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/test-phase14.ps1"
if ($LASTEXITCODE) { throw '3D reconstruction acceptance failed' }
Write-Output 'Phase 15 private visual hull checks passed.'
