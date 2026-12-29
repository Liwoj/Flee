#Requires -Version 7.4
param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}\z')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z', Options = 'None')][string]$SourceRevision,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z', Options = 'None')][string]$NotesRevision,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$Repository = (Resolve-Path -LiteralPath $Repository).Path
$shallow = git -C $Repository rev-parse --is-shallow-repository
if ($LASTEXITCODE -or $shallow -ne 'false') { throw 'Stable release notes require full history.' }
foreach ($revision in $SourceRevision, $NotesRevision) {
    $type = git -C $Repository cat-file -t $revision
    if ($LASTEXITCODE -or $type -cne 'commit') { throw "Expected a commit SHA, got $revision." }
}
git -C $Repository merge-base --is-ancestor $SourceRevision $NotesRevision
if ($LASTEXITCODE) { throw 'Notes revision must contain the selected source revision.' }

$path = "docs/release-notes/$Version.md"
$entry = git -C $Repository ls-tree $NotesRevision -- $path
if ($LASTEXITCODE -or !$entry -or $entry -cnotmatch '^100(644|755) blob ([a-f0-9]{40})\t') {
    throw "Expected a committed regular file at $path in $NotesRevision."
}

# Read the blob bytes directly. PowerShell's native text pipeline splits lines
# and cannot distinguish a final newline from an unterminated last line.
$start = [Diagnostics.ProcessStartInfo]::new('git', "cat-file blob $($Matches[2])")
$start.WorkingDirectory = $Repository
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true
$process = [Diagnostics.Process]::Start($start)
$stream = [IO.MemoryStream]::new()
try {
    $process.StandardOutput.BaseStream.CopyTo($stream)
    $process.WaitForExit()
    if ($process.ExitCode) { throw "Cannot read $path at $NotesRevision." }
    $bytes = $stream.ToArray()
} finally {
    $stream.Dispose()
    $process.Dispose()
}

. "$PSScriptRoot/StableNotesText.ps1"
$document = Read-StableNotesText $bytes
[pscustomobject]@{
    Version = $Version
    NotesRevision = $NotesRevision
    Notes = $document.Notes
    Sha256 = $document.Sha256
}
