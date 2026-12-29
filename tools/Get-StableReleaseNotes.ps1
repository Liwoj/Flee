#Requires -Version 7.4
param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}\z')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z')][string]$SourceRevision,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z')][string]$NotesRevision,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$Repository = (Resolve-Path -LiteralPath $Repository).Path
$shallow = git -C $Repository rev-parse --is-shallow-repository
if ($LASTEXITCODE -or $shallow -ne 'false') { throw 'Stable release notes require full history.' }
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

$notes = [Text.UTF8Encoding]::new($false, $true).GetString($bytes)
if ([string]::IsNullOrWhiteSpace($notes) -or $notes[0] -eq [char]0xfeff -or $notes.Contains([char]0)) {
    throw "Expected nonempty UTF-8 Markdown without BOM or NUL in $path."
}
[pscustomobject]@{
    Version = $Version
    NotesRevision = $NotesRevision
    Notes = $notes
    Sha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
}
