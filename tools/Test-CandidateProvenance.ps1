#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z', Options = 'None')][string]$SourceRevision
)

$ErrorActionPreference = 'Stop'
$head = git -C $Repository rev-parse --verify HEAD
if ($LASTEXITCODE -or $head -cne $SourceRevision) { throw 'Unexpected release source checkout.' }

$hashes = & "$PSScriptRoot/Get-CandidateHashes.ps1" -Directory $Directory -Version $Version
# Match the full archive, including files outside the packaged library and notices.
$expected = [IO.Path]::GetTempFileName()
try {
    git -C $Repository archive --format=zip --output=$expected $SourceRevision
    if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $expected).Hash -ne $hashes['source.zip']) {
        throw 'Candidate source.zip differs from the pinned Git archive.'
    }
} finally {
    [IO.File]::Delete($expected)
}

# Only load scripts from the workflow checkout. Treat the source checkout as data.
& "$PSScriptRoot/../test/Test-ReleaseArtifacts.ps1" -Repository $Repository -ExpectedVersion $Version `
    -Package (Join-Path $Directory "FleeNext.$Version.nupkg") -SourceArchive (Join-Path $Directory 'source.zip') |
    Write-Host
$hashes
