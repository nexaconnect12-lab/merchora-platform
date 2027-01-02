param([switch]$AsJson)
# Local caches only. No restore, feed refresh or transmission of package data.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $sdk=dotnet --version
    $dotnet=Split-Path (Get-Command dotnet.exe).Source
    Add-Type -Path (Join-Path $dotnet "sdk/$sdk/NuGet.Versioning.dll")
    $cache=Get-ChildItem "$env:USERPROFILE/AppData/Local/NuGet/v3-cache" -Filter vuln_index.dat -Recurse |
        Where-Object { $_.Directory.Name -match 'api.nuget.org' } | Select-Object -First 1
    if (!$cache) { throw 'Missing local NuGet advisory index' }
    $sources=@()
    $feeds=foreach ($part in 'base','update') {
        $file=Get-Item (Join-Path $cache.DirectoryName "vuln_data_$part.dat")
        $sources+=@{part=$part;cachedUtc=$file.LastWriteTimeUtc;sha256=(Get-FileHash $file).Hash}
        Get-Content $file -Raw | ConvertFrom-Json -AsHashtable
    }
    if ($feeds.Count -ne 2 -or !$feeds[0].Keys.Count -or $feeds[1] -isnot [System.Collections.IDictionary]) { throw 'Incomplete advisory cache' }
    $inventory=@{}
    $inputs=@{}
    $issues=@()
    $components=@{npm=@{};pub=@{};nuget=@{}}
    $counts=@{npm=0;pub=0;nuget=0}
    foreach ($path in git ls-files '*.csproj' '*/package-lock.json' '*/pubspec.lock') {
        if ($path.EndsWith('.csproj')) {
            $file=Join-Path (Split-Path $path) 'obj/project.assets.json'
            $assets=Get-Content $file -Raw | ConvertFrom-Json -AsHashtable
            if (!$assets.libraries -or $assets.project.restore.projectPath -ne (Resolve-Path $path).Path) { throw "Unresolved $path" }
            if ((Get-Item $path).LastWriteTimeUtc -gt (Get-Item $file).LastWriteTimeUtc) { $issues+="Review outdated assets $path" }
            foreach ($item in $assets.libraries.GetEnumerator()) {
                if ($item.Value.type -ne 'package') { continue }
                $counts.nuget++
                $name,$resolvedVersion=$item.Key.Split('/')
                $components.nuget["$path#$name"]=$resolvedVersion
                if ($item.Value.sha512 -notmatch '^[\w+/]{86}==$') { $issues+="Review package hash $($item.Key)" }
                $inventory[$item.Key]=$true
            }
            $inputs[$file]=(Get-FileHash $file).Hash
        } elseif ($path.EndsWith('package-lock.json')) {
            $lock=Get-Content $path -Raw | ConvertFrom-Json -AsHashtable
            if ($lock.packages.Count -lt 2) { throw "Empty $path" }
            foreach ($item in $lock.packages.GetEnumerator()) {
                if (!$item.Key) { continue }
                $counts.npm++
                $components.npm["$path#$($item.Key)"]=$item.Value.version
                if ($item.Value.integrity -notmatch '^sha512-[A-Za-z0-9+/]{86}==$' -or
                    $item.Value.resolved -cnotmatch '^https://registry\.npmjs\.org/' -or !$item.Value.version) {
                    $issues+="Review npm pin $path $($item.Key)"
                }
            }
        } else {
            $entries=(Get-Content $path -Raw) -split '(?m)^  \w+:\r?$'
            if ($entries.Count -lt 2) { throw "Empty $path" }
            foreach ($entry in $entries | Select-Object -Skip 1) {
                if ($entry -match '(?m)^    source: sdk\r?$') { continue }
                $counts.pub++
                $name=[regex]::Match($entry,'(?m)^      name: "?(\w+)"?\r?$').Groups[1].Value
                $resolvedVersion=[regex]::Match($entry,'(?m)^    version: "([^"]+)"\r?$').Groups[1].Value
                if (!$name) { throw 'Missing hosted package name' }
                $components.pub["$path#$name"]=$resolvedVersion
                if ($entry -notmatch '(?m)^    source: hosted\r?$' -or
                    $entry -notmatch '(?m)^      sha256: "?[0-9a-f]{64}"?\r?$' -or
                    $entry -notmatch '(?m)^      url: "https://pub\.dev"\r?$' -or
                    $entry -notmatch '(?m)^    version: "[^"]+"\r?$') { $issues+="Review pub pin $path entry $($counts.pub)" }
            }
        }
        $inputs[$path]=(Get-FileHash $path).Hash
    }
    if ($counts.Values -contains 0) { throw 'Missing dependency family' }
    function Test-CachedRange([string]$Range,[string]$Version) {
        [NuGet.Versioning.VersionRange]::Parse($Range).Satisfies([NuGet.Versioning.NuGetVersion]::Parse($Version))
    }
    if (!(Test-CachedRange '[1.0,2.0)' '1.0') -or (Test-CachedRange '[1.0,2.0)' '2.0')) { throw 'Version range check failed' }
    foreach ($key in $inventory.Keys) {
        $id,$version=$key.Split('/')
        foreach ($feed in $feeds) {
            foreach ($advisory in $feed[$id.ToLowerInvariant()]) {
                if (Test-CachedRange $advisory.versions $version) {
                    $issues+="Cached advisory $key severity $($advisory.severity) $($advisory.url)"
                }
            }
        }
    }
    $report=[ordered]@{revision=(git rev-parse HEAD);decision='HOLD';counts=$counts;distinctNuGet=$inventory.Count
        components=$components;feeds=$sources;inputs=$inputs;issues=$issues;unassessed=@('npm and pub advisories','containers','cache freshness')}
    if ($AsJson) {
        $report | ConvertTo-Json -Depth 6
        if ($issues.Count) { exit 2 }
        return
    }
    New-Item -Path .artifacts/security -ItemType Directory -Force | Out-Null
    $report | ConvertTo-Json -Depth 6 | Set-Content .artifacts/security/dependencies.json
    $counts
    Write-Output "$($inventory.Count) distinct NuGet entries, $($issues.Count) review items. Release HOLD."
    if ($issues.Count) { exit 2 }
} finally { Pop-Location }
