#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$SourceArchive
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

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

$revision = git -C $root rev-parse HEAD
if ($LASTEXITCODE) { throw 'Run this check from the release checkout.' }
git -C $root diff --quiet HEAD --
if ($LASTEXITCODE) { throw 'Check release artifacts against a clean checkout.' }
$files = @(git -C $root ls-tree -r --name-only HEAD -- src/Flee)
if ($LASTEXITCODE -or 'src/Flee/Flee.csproj' -cnotin $files) { throw 'Missing library source tree.' }

$packageZip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
try {
    $metadata = ([xml](Read-ArchiveText $packageZip 'Flee.nuspec')).package.metadata
    if ($metadata.license.type -cne 'expression' -or $metadata.license.InnerText -cne 'LGPL-3.0-only') {
        throw 'Expected the LGPL-3.0-only NuGet license expression.'
    }
    $url = 'https://github.com/Liwoj/Flee'
    if ($metadata.repository.url -cne $url -or $metadata.projectUrl -cne $url -or
        $metadata.repository.commit -cne $revision -or $metadata.readme -cne 'README.md') {
        throw 'Check the package repository, revision, project URL and readme.'
    }

    $project = [xml][IO.File]::ReadAllText((Join-Path $root 'src/Flee/Flee.csproj'))
    foreach ($framework in $project.Project.PropertyGroup.TargetFrameworks.Split(';')) {
        $binary = "lib/$framework/Flee.dll"
        if (!$packageZip.GetEntry($binary).Length) { throw "Missing or empty entry $binary" }
    }

    $sourceZip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SourceArchive).Path)
    try {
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
        "Checked the package for $revision and verified notices and $($files.Count) library files in both archives."
    }
    finally {
        $sourceZip.Dispose()
    }
}
finally {
    $packageZip.Dispose()
}
