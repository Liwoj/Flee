#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [string]$Selection
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$root/tools/NuGetPublication.ps1"

$number = '(?:0|[1-9][0-9]*)'
if ($Version -cnotmatch "^$number\.$number\.$number(?:-(?:preview|rc)\.[1-9][0-9]*)?\z") {
    throw 'Expected an exact release version without a v prefix.'
}
$tag = "v$Version"
$repo = 'repos/Liwoj/Flee'
$release = gh api "$repo/releases/tags/$tag" | ConvertFrom-Json
if ($LASTEXITCODE -or !$release.published_at -or $release.draft -or $release.tag_name -cne $tag -or
    $release.prerelease -ne $Version.Contains('-')) { throw "Expected a published release for $tag." }
$ref = gh api "$repo/git/ref/tags/$tag" | ConvertFrom-Json
$revision = $ref.object.sha
if ($LASTEXITCODE -or $ref.object.type -cne 'commit' -or $revision -cnotmatch '^[a-f0-9]{40}$' -or
    $revision -cne $release.target_commitish) { throw "Release and tag disagree for $tag." }

$names = "FleeNext.$Version.nupkg", "FleeNext.$Version.snupkg", 'source.zip'
$pages = $PSBoundParameters.ContainsKey('Selection')
if ($pages) {
    $record = ConvertFrom-Json -InputObject $Selection -NoEnumerate
    if ($record -isnot [pscustomobject] -or $Version.Contains('-') -or
        $record.version -isnot [string] -or $record.version -cne $Version -or
        $record.releaseId -isnot [string] -or $record.releaseId -cnotmatch '^[1-9][0-9]*\z' -or
        $record.releaseId -cne [string]$release.id -or
        $record.commit -isnot [string] -or $record.commit -cne $revision) {
        throw 'Published release differs from the Pages selection.'
    }
    if ($release.body -isnot [string] -or [string]::IsNullOrWhiteSpace($release.body)) {
        throw 'Missing published release notes.'
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes($release.body)
    $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
    if ($record.notesSha256 -isnot [string] -or $record.notesSha256 -cne $digest) {
        throw 'Published release notes differ from the Pages selection.'
    }
    if ($record.sha256 -isnot [pscustomobject] -or
        @($record.sha256.PSObject.Properties).Count -ne $names.Count -or
        (Compare-Object $names $record.sha256.PSObject.Properties.Name -CaseSensitive)) {
        throw 'Expected exactly three release hashes in the Pages selection.'
    }
    if ($release.assets.Count -ne $names.Count) { throw 'Expected exactly three release assets.' }
}

$directory = (New-Item -ItemType Directory -Path "$Output/release").FullName
foreach ($name in $names) {
    $asset = @($release.assets | Where-Object name -CEQ $name)
    if ($asset.Count -ne 1 -or $asset[0].state -cne 'uploaded') { throw "Missing release asset $name." }
    $url = "https://github.com/Liwoj/Flee/releases/download/$tag/$name"
    Invoke-WebRequest $url -OutFile "$directory/$name" -TimeoutSec 60
    $hash = (Get-FileHash "$directory/$name" -Algorithm SHA256).Hash.ToLowerInvariant()
    if ("sha256:$hash" -cne $asset[0].digest) {
        throw "Release asset digest mismatch for $name."
    }
    if ($pages -and ($record.sha256.$name -isnot [string] -or $record.sha256.$name -cne $hash)) {
        throw "Release asset differs from the Pages selection: $name."
    }
}

$package = "$directory/FleeNext.$Version.nupkg"
$symbols = "$directory/FleeNext.$Version.snupkg"
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $frameworks = @($zip.Entries.FullName -clike 'lib/*/Flee.dll' | ForEach-Object { $_.Split('/')[1] })
    $files = $zip.Entries.FullName -clike 'source/src/Flee/*.cs' -creplace '^source/', ''
    & "$PSScriptRoot/Test-ReleaseSymbols.ps1" -Symbols $symbols -Package $zip -Frameworks $frameworks `
        -Sources $files -Version $Version -Revision $revision
} finally { $zip.Dispose() }

$state = Get-NuGetState $Version $package $symbols -DownloadDirectory $Output
if ($state -ne 'Ready') {
    throw "FleeNext $Version pending ($state). Check NuGet validation and retry verification later."
}
$hash = (Get-FileHash "$Output/fleenext.$Version.nupkg").Hash
Write-Host "Verified FleeNext $Version on NuGet.org, including the listing, signature, content and symbols."
if ($env:GITHUB_OUTPUT) { "package_hash=$hash" >> $env:GITHUB_OUTPUT }
