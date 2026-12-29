#Requires -Version 7.4
# Run in an isolated pwsh process. The GitHub service and downstream package
# checks are local doubles. No package is published or downloaded.
$ErrorActionPreference = 'Stop'
$LASTEXITCODE = 0
$root = Split-Path $PSScriptRoot -Parent
$sample = Join-Path $root ".scratch/pages-verification-$([guid]::NewGuid())"
$env:GITHUB_OUTPUT = "$sample/output"
$version = '2.0.1'
$commit = 'a' * 40
$published = @{
    id = 42; tag_name = "v$version"; target_commitish = $commit; body = "## Příklady`n"
    published_at = '2026-01-01'; draft = $false; prerelease = $false
}
$record = @{
    version = $version; releaseId = '42'; commit = $commit; sha256 = @{}
    notesSha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($published.body))).ToLowerInvariant()
}

function gh($Command, $Path) {
    switch ($Path) {
        "repos/Liwoj/Flee/releases/tags/v$version" { $published | ConvertTo-Json -Depth 4 }
        "repos/Liwoj/Flee/git/ref/tags/v$version" {
            @{object=@{type='commit'; sha=$commit}} | ConvertTo-Json
        }
        default { throw "Unexpected GitHub request $Command $Path" }
    }
}

function Invoke-WebRequest($Uri, $OutFile, $TimeoutSec) {
    $name = Split-Path $OutFile -Leaf
    if ($Uri -cne "https://github.com/Liwoj/Flee/releases/download/v$version/$name") {
        throw "Unexpected request $Uri"
    }
    Copy-Item -LiteralPath "$sample/$name" -Destination $OutFile
}

function Invoke-Verification {
    & "$sample/test/Test-PublishedRelease.ps1" -Version $version -Output "$sample/$([guid]::NewGuid())" @args
}

function Assert-Rejected($Patch, $Expected) {
    $changed = $record.Clone()
    foreach ($key in $Patch.Keys) { $changed[$key] = $Patch[$key] }
    try { Invoke-Verification -Selection ($changed | ConvertTo-Json -Compress) }
    catch {
        if ($_.Exception.Message -notlike $Expected) { throw }
        return
    }
    throw "Expected rejection at $($MyInvocation.Line)"
}

$null = New-Item -ItemType Directory -Path $sample
try {
    $null = New-Item -ItemType Directory -Path "$sample/test", "$sample/tools"
    Copy-Item "$PSScriptRoot/Test-PublishedRelease.ps1" "$sample/test"
    Set-Content "$sample/test/Test-ReleaseSymbols.ps1" 'param($Symbols, $Package, $Frameworks, $Sources, $Version, $Revision)
        if ($Revision -cne $commit) { throw "Unexpected symbol revision." }'
    Set-Content "$sample/tools/NuGetPublication.ps1" 'function Get-NuGetState($Version, $Package, $Symbols, $DownloadDirectory) {
        Copy-Item $Package "$DownloadDirectory/fleenext.$Version.nupkg"
        return "Ready"
    }'
    $archive = [IO.Compression.ZipFile]::Open("$sample/FleeNext.$version.nupkg", 'Create')
    try {
        $null = $archive.CreateEntry('lib/net10.0/Flee.dll')
        $null = $archive.CreateEntry('source/src/Flee/Example.cs')
    } finally { $archive.Dispose() }
    Set-Content "$sample/FleeNext.$version.snupkg" 'symbols'
    Set-Content "$sample/source.zip" 'source'
    $published.assets = @(foreach ($name in "FleeNext.$version.nupkg", "FleeNext.$version.snupkg", 'source.zip') {
        $hash = (Get-FileHash "$sample/$name").Hash.ToLowerInvariant()
        $record.sha256[$name] = $hash
        @{name=$name; digest="sha256:$hash"; state='uploaded'}
    })

    Invoke-Verification 6>$null
    Invoke-Verification -Selection ($record | ConvertTo-Json -Compress) 6>$null
    if (@(Get-Content $env:GITHUB_OUTPUT -ErrorAction Stop).Count -ne 2) { throw 'Expected two verified package hashes.' }
    Assert-Rejected @{version='2.0.2'} 'Published release differs*'
    Assert-Rejected @{commit='b' * 40} 'Published release differs*'
    Assert-Rejected @{releaseId='43'} 'Published release differs*'
    Assert-Rejected @{notesSha256='b' * 64} 'Published release notes differ*'
    Assert-Rejected @{sha256=$null} 'Expected exactly three*'
    Assert-Rejected @{sha256=@{}} 'Expected exactly three release hashes*'
    $published.assets += @{name='extra.zip'}
    Assert-Rejected @{} 'Expected exactly three release assets.'
    $published.assets = $published.assets[0..2]
    foreach ($name in $record.sha256.Keys) {
        $hashes = $record.sha256.Clone()
        $hashes[$name] = 'b' * 64
        Assert-Rejected @{sha256=$hashes} "Release asset differs*$name."
        $hashes.Remove($name)
        Assert-Rejected @{sha256=$hashes} 'Expected exactly three*'
    }
    $published.body = ' '
    Assert-Rejected @{} 'Missing published release notes.'
    Write-Host 'Pages release verification checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
