#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('stable', 'preview', 'rc')][string]$Channel = 'stable',
    [ValidateSet('auto', 'patch', 'minor', 'major')][string]$Bump = 'auto',
    [string]$Target = 'HEAD',
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Repository = (Resolve-Path -LiteralPath $Repository).Path
$Channel = $Channel.ToLowerInvariant()
$Bump = $Bump.ToLowerInvariant()

function Invoke-ReleaseGit {
    git -C $Repository @args
    if ($LASTEXITCODE) { throw "Git failed while resolving release history ($args)." }
}

if ((Invoke-ReleaseGit rev-parse --is-shallow-repository) -ne 'false') {
    throw 'Release proposals require full history and tags. Use fetch-depth: 0 in CI.'
}
$head = Invoke-ReleaseGit rev-parse --verify --end-of-options "$Target^{commit}"

. "$PSScriptRoot/ReleaseNotes.ps1"
$baseline = Get-ReleaseBaseline $Repository $head
$previous = $baseline.Version
$changes = Get-ReleaseRange $Repository $baseline.Revision $head
$minimum = $changes.Bump

$proposal = [pscustomobject]@{
    BaseRevision = $baseline.Revision
    NotesBaseRevision = $baseline.Revision
    NotesBaseTag = $baseline.Tag
    BaseVersion = $previous.ToString()
    TargetRevision = $head
    Bump = $minimum
    Version = $null
    Notes = ''
}
if ($minimum -eq 'none') {
    if ($Bump -ne 'auto') { throw 'No releasable changes in this range.' }
    return $proposal
}

$levels = 'patch', 'minor', 'major'
if ($Bump -eq 'auto') { $Bump = $minimum }
if ($levels.IndexOf($Bump) -lt $levels.IndexOf($minimum)) {
    throw "A $Bump bump is below the required $minimum bump."
}
$proposal.Bump = $Bump
$version = Get-StableVersion $previous $Bump
if (Invoke-ReleaseGit tag --list "v$version") {
    throw "Tag v$version already exists outside the selected history."
}
$notesBase = Get-NotesBaseline $Repository $baseline $head $version $Channel

# Tags reserve versions repository-wide, even when created on another branch.
if ($Channel -ne 'stable') {
    $prefix = "v$version-$Channel."
    $last = 0L
    foreach ($tag in (Invoke-ReleaseGit tag --list "$prefix*")) {
        $number = $tag.Substring($prefix.Length)
        if ($number -cmatch '^[1-9][0-9]*$') { $last = [Math]::Max($last, [long]$number) }
    }
    $version = "$version-$Channel.$($last + 1)"
}

$proposal.Version = $version

$proposal.NotesBaseRevision = $notesBase.Revision
$proposal.NotesBaseTag = $notesBase.Tag
if ($notesBase.Revision -ne $baseline.Revision) {
    $prior = Get-ReleaseRange $Repository $baseline.Revision $notesBase.Revision
    $changes = Get-ReleaseDelta $prior $changes
}
$proposal.Notes = Format-ReleaseNotes $changes $version
if ($Channel -ne 'stable') {
    if (!$changes.Commits.Count -and !$changes.Reversals.Count) {
        $message = if ($notesBase.Revision -eq $head) { 'No source changes' } else { 'No additional user-visible changes' }
        $proposal.Notes += "`n$message since $($notesBase.Tag).`n"
    }
    $compare = 'https://github.com/Liwoj/Flee/compare'
    if ($notesBase.Revision -ne $baseline.Revision -and $notesBase.Revision -ne $head) {
        $proposal.Notes += "`n[Changes since $($notesBase.Tag)]($compare/$($notesBase.Revision)...$head)`n"
    }
    $proposal.Notes += "`n[All changes since $previous]($compare/$($baseline.Revision)...$head)`n"
}
$proposal
