#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Base = 'origin/master',
    [string]$Head = 'HEAD',
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseNotes.ps1"
$Repository = (Resolve-Path -LiteralPath $Repository).Path
$before = & "$PSScriptRoot/Get-ReleaseProposal.ps1" -Repository $Repository -Target $Base
$tip = git -C $Repository rev-parse --verify --end-of-options "$Head^{commit}"
if ($LASTEXITCODE) { throw "Cannot resolve PR head $Head." }

# Use the base branch's stable tag even when the PR branched before that release.
$range = "$($before.TargetRevision)..$tip"
$pr = Get-ReleaseRange $Repository $range
$lines = @(
    '## Release notes preview'
    ''
    if (!$pr.Commits.Count) {
        'This PR adds no release notes and leaves the proposed version unchanged.'
    } else {
        $levels = 'none', 'patch', 'minor', 'major'
        $raised = $levels.IndexOf($pr.Bump) -gt $levels.IndexOf($before.Bump)
        $after = if ($raised) { Get-StableVersion $before.BaseVersion $pr.Bump } else { $before.Version }
        '| Release impact | Value |'
        '| --- | --- |'
        "| Minimum required by this PR | $($pr.Bump) |"
        "| Proposed version before PR | $($before.Version ?? 'No release') |"
        "| Proposed version after PR | $after |"
        "| Release notes added | $($pr.Commits.Count) |"
        ''
        if ($raised -and $before.Version) {
            "> This PR raises the minimum release from $($before.Bump) to $($pr.Bump)."
            ''
        }
        $notes = Format-ReleaseNotes $pr $after
        ($notes -replace '^## FleeNext [^\n]+\n', '').Trim()
        ''
        '### Commit classification'
        ''
        '| Commit | Minimum release | Release notes |'
        '| --- | --- | --- |'
        $included = @{}
        foreach ($commit in $pr.Commits) { $included[$commit.id] = Get-MinimumBump $commit }
        $history = git -C $Repository log --no-merges --reverse --format='%H %s' $range
        if ($LASTEXITCODE) { throw "Cannot list commits in $range." }
        foreach ($entry in $history) {
            $id, $subject = $entry -split ' ', 2
            $label = [Net.WebUtility]::HtmlEncode($subject).Replace('|', '&#124;').Replace([string][char]96, '&#96;')
            $row = if ($included.ContainsKey($id)) { "$($included[$id]) | Included" } else { 'Internal | —' }
            "| <code>$($id.Substring(0,7)) $label</code> | $row |"
        }
    }
)
$lines -join "`n"
