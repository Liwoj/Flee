# Shared by the release proposal and the PR preview.
. "$PSScriptRoot/ReleaseBaseline.ps1"
. "$PSScriptRoot/ReleaseReverts.ps1"

function Get-ReleaseRange($Repository, $Base, [string[]]$Heads) {
    # Use a reviewed, full-SHA commit parser in cliff.toml for exceptions.
    $reviewed = @()
    $resolution = Get-ReleaseReverts $Repository $Base $Heads $reviewed

    $cliff = & "$PSScriptRoot/Restore-Tools.ps1" -Tool git-cliff -CheckOnly
    $options = @('--offline', '--no-exec', '--config', "$PSScriptRoot/../cliff.toml",
        '--repository', $Repository, '--ignore-tags', '.*')
    # A PR can have two divergent tips. Count shared commits only once.
    $seen = @{}
    foreach ($id in $resolution.Excluded) { $seen[$id] = $true }
    $context = $null
    $changes = @(foreach ($tip in $Heads) {
        if ($Base -eq $tip) { continue }
        $json = & $cliff @options --context "$Base..$tip"
        if ($LASTEXITCODE) { throw "Cannot parse $Base..$tip." }
        $releases = @($json | ConvertFrom-Json)
        if ($releases.Count -gt 1) { throw 'Expected a single release context.' }
        foreach ($release in $releases) {
            $context = $release
            foreach ($commit in $release.commits) {
                if (!$seen.ContainsKey($commit.id)) {
                    $seen[$commit.id] = $true
                    $commit
                }
            }
        }
    })
    foreach ($id in $resolution.Reviewed) {
        if (!$seen.ContainsKey($id)) { throw "Missing git-cliff classification for reviewed revert $id." }
    }
    [pscustomobject]@{
        Commits = $changes
        Bump = Get-MinimumBump $changes
        Cliff = $cliff
        Options = $options
        Context = $context
        Reversals = @()
        Excluded = $resolution.Excluded
    }
}

# Compare effective sets, so restoring a previously reverted change brings
# back its original classification, links and release-note footer.
function Get-ReleaseDelta($Before, $After) {
    $delta = $After.psobject.Copy()
    $previousIds = @($Before.Commits.id)
    $delta.Commits = @($After.Commits | Where-Object { $_.id -notin $previousIds })
    $delta.Reversals = @($Before.Commits | Where-Object { $_.id -in $After.Excluded })
    $delta.Bump = Get-MinimumBump $delta.Commits
    $delta
}

function Get-MinimumBump($Changes) {
    if (!$changes) {
        'none'
    } elseif ($changes.breaking -contains $true) {
        'major'
    } elseif ($changes.group -contains 'Features') {
        'minor'
    } else {
        'patch'
    }
}

function Get-StableVersion([version]$Previous, $Bump) {
    switch ($Bump) {
        'major' { "$($previous.Major + 1).0.0" }
        'minor' { "$($previous.Major).$($previous.Minor + 1).0" }
        'patch' { "$($previous.Major).$($previous.Minor).$($previous.Build + 1)" }
    }
}

function Format-ReleaseNotes($Changes, $Version) {
    $cliff = $Changes.Cliff
    $options = $Changes.Options
    $markdown = "## FleeNext $Version"
    if ($Changes.Commits.Count) {
        # Render the same classified, filtered commits used for the calculation.
        $context = $Changes.Context
        $context.version = "v$Version"
        $context.commits = $Changes.Commits
        $markdown = $context | ConvertTo-Json -AsArray -Depth 30 -Compress |
            & $cliff @options --from-context -
        if ($LASTEXITCODE -or !$markdown) { throw "Cannot render release notes for $Version." }
    }
    $text = ($markdown -join "`n").Trim() + "`n"
    if ($Changes.Reversals.Count) {
        $text += "`n### Reverted changes`n`n"
        foreach ($item in $Changes.Reversals) {
            $note = $item.footers | Where-Object token -CEQ 'Release-note' | Select-Object -First 1
            $subject = [Net.WebUtility]::HtmlEncode(($note.value ?? $item.message))
            $text += "- Reverted $subject ([original commit](https://github.com/Liwoj/Flee/commit/$($item.Id)))`n"
        }
    }
    $text
}
