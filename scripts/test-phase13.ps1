# Analytics uses the same order books, Chromium workflow and release checks as checkout.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/test-phase12.ps1"
if ($LASTEXITCODE) { throw 'Analytics rehearsal failed' }
Write-Output 'Phase 13 isolated seller analytics checks passed.'
