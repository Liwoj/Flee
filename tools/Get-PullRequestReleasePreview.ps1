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
function Resolve-Tip($Ref) {
    $id = git -C $Repository rev-parse --verify --end-of-options "$Ref^{commit}"
    if ($LASTEXITCODE) { throw "Cannot resolve PR revision $Ref." }
    $id
}

if ((Invoke-BaselineGit $Repository rev-parse --is-shallow-repository) -ne 'false') {
    throw 'PR previews require full history and tags.'
}
$baseTip = Resolve-Tip $Base
$tip = Resolve-Tip $Head
$range = "$baseTip..$tip"
$baseline = Get-ReleaseBaseline $Repository $baseTip
$before = Get-ReleaseRange $Repository $baseline.Revision $baseTip
$beforeVersion = Get-StableVersion $baseline.Version $before.Bump

# A merge can bring in a stable tag, cancel a pending feature or restore it.
# Resolve the union before pairing reverts, even when the PR started on an older line.
$heads = @($baseTip, $tip)
$mergedBase = Get-ReleaseBaseline $Repository $heads
$combined = Get-ReleaseRange $Repository $mergedBase.Revision $heads
$after = Get-StableVersion $mergedBase.Version $combined.Bump
$pr = Get-ReleaseDelta $before $combined
$lines = @(
    '## Release notes preview'
    ''
    if (!$pr.Commits.Count -and !$pr.Reversals.Count -and $beforeVersion -eq $after) {
        'This PR adds no release notes and leaves the proposed version unchanged.'
    } else {
        $levels = 'none', 'patch', 'minor', 'major'
        $raised = $levels.IndexOf($combined.Bump) -gt $levels.IndexOf($before.Bump)
        '| Release impact | Value |'
        '| --- | --- |'
        "| Minimum required by this PR | $($pr.Bump) |"
        "| Proposed version before PR | $($beforeVersion ?? 'No release') |"
        "| Proposed version after PR | $($after ?? 'No release') |"
        "| Release notes added | $($pr.Commits.Count) |"
        "| Release notes removed | $($pr.Reversals.Count) |"
        ''
        if ($raised -and $beforeVersion) {
            "> This PR raises the minimum release from $($before.Bump) to $($combined.Bump)."
            ''
        }
        if ($pr.Commits.Count -or $pr.Reversals.Count) {
            $notes = Format-ReleaseNotes $pr ($after ?? 'Unreleased')
            ($notes -replace '^## FleeNext [^\n]+\n', '').Trim()
        }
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
            $row = if ($included.ContainsKey($id)) { "$($included[$id]) | Included" } elseif ($id -in $combined.Excluded) { 'Revert pair | —' } else { 'Internal | —' }
            "| <code>$($id.Substring(0,7)) $label</code> | $row |"
        }
    }
)
$lines -join "`n"
