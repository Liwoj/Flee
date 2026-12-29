# Compare the reverse of the original change with the actual revert. Raw, fully
# quoted paths and full object IDs preserve case, modes, binary files and deletes.
function Get-RevertDelta($Repository, $From, $To) {
    $delta = git -C $Repository -c core.quotePath=true diff-tree -r --raw --no-abbrev --no-renames `
        --no-ext-diff --no-textconv --ignore-submodules=none --no-commit-id $From $To
    if ($LASTEXITCODE -or !$delta) { throw "Cannot verify an empty or unreadable revert delta $From..$To." }
    $delta -join "`n"
}

function Get-ReleaseReverts($Repository, $Base, [string[]]$Heads, [string[]]$Reviewed = @()) {
    # Select candidates before git-cliff filters out their messages. Descendants
    # must precede ancestors even with skewed commit dates and multiple PR tips.
    $pattern = '^[[:space:]]*(revert(\(|!?:| ")|this[[:space:]]+reverts[[:space:]]+commit)'
    $candidates = git -C $Repository log --topo-order --no-merges --format=%H -i `
        --extended-regexp --grep=$pattern @Heads "^$Base"
    if ($LASTEXITCODE) { throw 'Cannot read release history for revert detection.' }

    $targets = @{}
    $excluded = @{}
    $reviewedIds = @()
    foreach ($id in $candidates) {
        if ($id -in $Reviewed) {
            $reviewedIds += $id
            continue
        }
        $message = @(git -C $Repository show -s --format=%B $id)
        if ($LASTEXITCODE) { throw "Cannot inspect revert $id." }
        $markers = @($message -match '^\s*This\s+reverts\s+commit')
        if ($message[0] -notmatch '^\s*revert(\(|!?:| ")') {
            if ($markers.Count) { throw "Review revert marker in non-revert commit $id." }
            continue
        }
        if ($markers.Count -ne 1 -or $markers[0] -notmatch '^This reverts commit ([0-9a-f]{40})\.$') {
            throw "Review revert $id. Expected exactly one 'This reverts commit <full SHA>.' line."
        }
        $target = $Matches[1].ToLowerInvariant()
        if ($targets.ContainsKey($target)) { throw "Review duplicate reverts of $target." }
        $targets[$target] = $id
        $parent = git -C $Repository show -s --format=%P $target
        if ($LASTEXITCODE -or $parent -notmatch '^[0-9a-f]{40}$') {
            throw "Review revert $id. Target $target must have exactly one parent."
        }
        git -C $Repository merge-base --is-ancestor $target "$id^"
        if ($LASTEXITCODE) { throw "Review revert $id. Target $target is not an ancestor." }
        $inverse = Get-RevertDelta $Repository $target $parent
        $actual = Get-RevertDelta $Repository "$id^" $id
        if (![string]::Equals($inverse, $actual, [StringComparison]::Ordinal)) {
            throw "Review revert $id. The changed paths, modes or blobs do not exactly reverse $target."
        }

        # Validate even a canceled revert, but never let it cancel a second pair.
        if ($excluded.ContainsKey($id)) { continue }
        git -C $Repository merge-base --is-ancestor $target $Base
        if ($LASTEXITCODE -eq 1) {
            $excluded[$id] = $true
            $excluded[$target] = $true
        } elseif ($LASTEXITCODE -eq 0) {
            throw "Review revert $id of stable commit $target. See the release checklist."
        } else {
            throw "Cannot verify the release baseline for revert $id."
        }
    }
    [pscustomobject]@{
        Excluded = @($excluded.Keys)
        Reviewed = $reviewedIds
    }
}
