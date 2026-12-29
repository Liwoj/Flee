#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Title,
    [string]$Base = 'origin/master',
    [string]$Head = 'HEAD',
    [string]$Repository = (Split-Path $PSScriptRoot -Parent),
    [switch]$Synchronization,
    [string]$FinalCommit
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseNotes.ps1"
$Repository = (Resolve-Path -LiteralPath $Repository).Path
function Resolve-Commit($Ref) {
    Invoke-BaselineGit $Repository rev-parse --verify --end-of-options "$Ref^{commit}"
}

$convco = & "$PSScriptRoot/Restore-Tools.ps1" -Tool convco -CheckOnly
if ($Title -match '[\r\n]' -or $Title -cne $Title.Trim()) { throw 'Use a single, trimmed PR title.' }
$Title | & $convco check -C $Repository --from-stdin | Out-Host
if ($LASTEXITCODE) { throw 'Edit the PR title to use Conventional Commits, e.g. fix(parser): handle empty input.' }
if ((Invoke-BaselineGit $Repository rev-parse --is-shallow-repository) -ne 'false') {
    throw 'Fetch full history before checking merge metadata.'
}
$Base = Resolve-Commit $Base
$Head = Resolve-Commit $Head

function Get-Preview {
    if ($Synchronization) { return 'Merge required: preserve synchronization ancestry.' }
    # A reverted target may predate the PR base. Let the release preview verify
    # the pair against its stable baseline, retaining both original IDs.
    $reverts = Invoke-BaselineGit $Repository log --no-merges -i --extended-regexp --format=%H `
        '--grep=^[[:space:]]*(revert(\(|!?:| ")|this[[:space:]]+reverts[[:space:]]+commit)' "$Base..$Head"
    if ($reverts) {
        return 'Merge required: preserve revert targets and their original commit IDs.'
    }
    $changes = Get-ReleaseRange $Repository $Base $Head

    # Classify the title alone under the same rules as a published commit.
    $options = $changes.Options
    $json = & $changes.Cliff @options --context "$Head..$Head" --with-commit $Title
    if ($LASTEXITCODE) { throw 'Cannot classify the PR title.' }
    $impact = Get-MinimumBump ($json | ConvertFrom-Json).commits
    $levels = 'none', 'patch', 'minor', 'major'
    if ($levels.IndexOf($impact) -lt $levels.IndexOf($changes.Bump)) {
        throw "Edit the PR title. Its impact is $impact, but the commits require $($changes.Bump). Use fix for patches, feat for features and ! for breaking changes."
    }
    if ($impact -ne $changes.Bump) {
        Write-Warning "Squashing raises the release impact from $($changes.Bump) to $impact. Check the title."
    }

    # Read internal commits too. They can carry issue references omitted by git-cliff.
    $log = Invoke-BaselineGit $Repository log --reverse --no-merges --format=%B%x00 "$Base..$Head"
    $breaking = @()
    $notes = @()
    $issues = @()
    foreach ($message in (($log -join "`n") -split "`0")) {
        # git-cliff can skip the entire commit when a separator contains spaces.
        if ($message -match '\n[ \t]+\n') {
            $subject = ($message.Trim() -split '\n', 2)[0]
            throw "Remove spaces or tabs from blank lines in '$subject' so git-cliff can classify the commit."
        }
        $parts = $message.Trim() -split '\n\n'
        if ($parts.Count -lt 2) { continue }
        if ($parts[0..($parts.Count - 2)] -cmatch '(?m)^(BREAKING[ -]CHANGE:|Release-note:|Fixes |Refs )') {
            return 'Merge required: release metadata outside the final footer block.'
        }
        $lines = $parts[-1] -split "`n"
        if (!($lines -cmatch '^(BREAKING[ -]CHANGE:|Release-note:|Fixes |Refs )')) { continue }
        foreach ($line in $lines) {
            if ($line -cmatch '^BREAKING[ -]CHANGE: (.+)$') { $breaking += "BREAKING CHANGE: $($Matches[1])" }
            elseif ($line -cmatch '^Release-note: .+') { $notes += $line }
            elseif ($line -cmatch '^(Fixes|Refs) (#\d+|https://github\.com/\S+)$') { $issues += $line }
            elseif ($line -cnotmatch '^(Signed-off-by|Co-authored-by): .+') {
                return 'Merge required: preserve ambiguous or multiline footers.'
            }
        }
    }
    $breaking = @($breaking | Select-Object -Unique)
    $notes = @($notes | Select-Object -Unique)
    if ($breaking.Count -gt 1 -or $notes.Count -gt 1) {
        return 'Merge required: preserve distinct breaking changes or release notes.'
    }
    if ($notes.Count -and $changes.Commits.Count -gt 1) {
        Write-Warning 'The single Release-note replaces the whole PR in incremental notes. Check that it covers all changes.'
    }
    $footers = $breaking + $notes + @($issues | Select-Object -Unique)
    if (!$footers.Count) { return $Title }
    return $Title + "`n`n" + ($footers -join "`n")
}

$preview = Get-Preview
if ($FinalCommit) {
    $final = Resolve-Commit $FinalCommit
    $parents = Invoke-BaselineGit $Repository show -s --format=%P $final
    if ($parents -eq "$Base $Head") { return 'Verified both merge parents and preserved history.' }
    if ($parents -ne $Base -or $preview.StartsWith('Merge required:')) {
        throw 'Unexpected integration parents or a required merge was squashed.'
    }
    $actual = (Invoke-BaselineGit $Repository show -s --format=%B $final) -join "`n"
    $actual = ($actual.TrimEnd() -creplace '(\n+Co-authored-by: [^\n]+)+\z', '')
    if ($actual -cne $preview -and ($actual -creplace '^([^\n]+) \(#\d+\)(?=\n|$)', '$1') -cne $preview) {
        throw 'Final squash message differs from the preview. Review before release.'
    }
}
$preview
