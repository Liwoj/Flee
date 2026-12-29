#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$SourceArchive,
    [Parameter(Mandatory)][string]$ExpectedVersion,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Repository).Path

function Read-ArchiveText([IO.Compression.ZipArchive]$Archive, [string]$Name) {
    $entry = $Archive.GetEntry($Name)
    if (!$entry -or !$entry.Length) {
        throw "Missing or empty entry $Name"
    }
    $reader = [IO.StreamReader]::new($entry.Open())
    try {
        return $reader.ReadToEnd().Replace("`r`n", "`n")
    }
    finally {
        $reader.Dispose()
    }
}

function Assert-ReleaseAssembly([IO.Compression.ZipArchiveEntry]$Entry, [string]$Version, [string]$Commit) {
    $path = [IO.Path]::GetTempFileName()
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($Entry, $path, $true)
        $identity = [Reflection.AssemblyName]::GetAssemblyName($path).FullName
        if ($identity -cne 'Flee, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null') {
            throw "Unexpected assembly identity in $($Entry.FullName): $identity"
        }
        $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($path)
        $fileVersion = $Version.Split('-')[0] + '.0'
        if ($info.FileVersion -cne $fileVersion -or $info.ProductVersion -cne "$Version+$Commit") {
            throw "Unexpected versions in $($Entry.FullName): $($info.FileVersion), $($info.ProductVersion)"
        }
    }
    finally {
        [IO.File]::Delete($path)
    }
}

$number = '(?:0|[1-9][0-9]*)'
if ($ExpectedVersion -cnotmatch "^$number\.$number\.$number(?:-(?:preview|rc)\.[1-9][0-9]*)?\z") {
    throw "Expected a stable, preview or RC version, got '$ExpectedVersion'."
}

$revision = git -C $root rev-parse HEAD
if ($LASTEXITCODE) { throw 'Run this check from the release checkout.' }
git -C $root diff --quiet HEAD --
if ($LASTEXITCODE) { throw 'Check release artifacts against a clean checkout.' }
$files = @(git -C $root ls-tree -r --name-only HEAD -- src/Flee)
if ($LASTEXITCODE -or 'src/Flee/Flee.csproj' -cnotin $files) { throw 'Missing library source tree.' }

$packageZip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
try {
    $metadata = ([xml](Read-ArchiveText $packageZip 'FleeNext.nuspec')).package.metadata
    $content = $packageZip.Entries.FullName -match '^(content|contentFiles)/'
    if ($content -or $metadata.contentFiles) {
        throw "Unexpected NuGet consumer content: $($content -join ', ')"
    }
    if ($metadata.id -cne 'FleeNext' -or $metadata.version -cne $ExpectedVersion) {
        throw "Expected FleeNext $ExpectedVersion, got $($metadata.id) $($metadata.version)."
    }
    if ($metadata.title -cne $metadata.id) { throw "Package title must match $($metadata.id)." }
    if ($metadata.license.type -cne 'expression' -or $metadata.license.InnerText -cne 'LGPL-3.0-only') {
        throw 'Expected the LGPL-3.0-only NuGet license expression.'
    }
    $url = 'https://github.com/Liwoj/Flee'
    if ($metadata.repository.url -cne $url -or $metadata.projectUrl -cne $url -or
        $metadata.repository.commit -cne $revision -or $metadata.readme -cne 'README.md') {
        throw 'Check the package repository, revision, project URL and readme.'
    }

    $project = [xml][IO.File]::ReadAllText((Join-Path $root 'src/Flee/Flee.csproj'))
    $frameworks = $project.Project.PropertyGroup.TargetFrameworks.Split(';')
    & "$PSScriptRoot/Test-ReleaseSymbols.ps1" -Symbols ([IO.Path]::ChangeExtension($Package, 'snupkg')) `
        -Package $packageZip -Frameworks $frameworks -Sources $files -Version $ExpectedVersion -Revision $revision
    foreach ($framework in $frameworks) {
        $binary = "lib/$framework/Flee.dll"
        $entry = $packageZip.GetEntry($binary)
        if (!$entry.Length) { throw "Missing or empty entry $binary" }
        Assert-ReleaseAssembly $entry $ExpectedVersion $revision

        $documentation = [xml](Read-ArchiveText $packageZip "lib/$framework/Flee.xml")
        $summary = $documentation.SelectSingleNode('/doc/members/member[@name="T:Flee.PublicTypes.ExpressionContext"]/summary')
        if ($documentation.doc.assembly.name -cne 'Flee' -or [string]::IsNullOrWhiteSpace($summary.InnerText)) {
            throw "Missing Flee API documentation for $framework."
        }
    }

    $sourceZip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SourceArchive).Path)
    try {
        if ($sourceZip.Comment -cne $revision) { throw 'Source ZIP does not identify the release commit.' }
        $notices = @('LICENSE', 'LICENSES/GPL-3.0.txt', 'LICENSES/Grammatica.txt', 'NOTICE.md', 'README.md')
        foreach ($file in $notices + $files) {
            $expected = [IO.File]::ReadAllText((Join-Path $root $file)).Replace("`r`n", "`n")
            if ((Read-ArchiveText $sourceZip $file) -cne $expected) {
                throw "Source archive differs from checkout at $file"
            }
            $entry = if ($file.StartsWith('src/')) { "source/$file" } else { $file }
            if ((Read-ArchiveText $packageZip $entry) -cne $expected) {
                throw "NuGet package differs from checkout at $entry"
            }
        }
        $sources = @($packageZip.Entries | Where-Object { $_.FullName.StartsWith('source/') })
        if ($sources.Count -ne $files.Count) { throw 'Unexpected files in the packaged library sources.' }
        "Checked FleeNext $ExpectedVersion for $revision and verified notices and $($files.Count) library files in both archives."
    }
    finally {
        $sourceZip.Dispose()
    }
}
finally {
    $packageZip.Dispose()
}
