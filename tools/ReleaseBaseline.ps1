# All callers supply resolved commit IDs. Tags may be lightweight or annotated.
function Invoke-BaselineGit($Repository) {
    git -C $Repository @args
    if ($LASTEXITCODE) { throw "Git failed while resolving the release baseline ($args)." }
}

function Get-LatestStableTag($Repository, [string[]]$Heads, $Pattern = 'v*') {
    # Multiple --merged filters include the union of both sides of a proposed merge.
    $filters = foreach ($tip in $Heads) { '--merged'; $tip }
    $tags = Invoke-BaselineGit $Repository tag --list @filters --sort=-version:refname $Pattern
    $tags | Where-Object { $_ -cmatch '^v(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}$' } |
        Select-Object -First 1
}

function Get-ReleaseBaseline($Repository, [string[]]$Heads) {
    $tag = Get-LatestStableTag $Repository $Heads
    if ($tag) {
        return [pscustomobject]@{
            Tag = $tag
            Revision = Invoke-BaselineGit $Repository rev-parse --verify "refs/tags/$tag^{commit}"
            Version = [version]$tag.Substring(1)
        }
    }

    $upstream = 'f3b4fe20653f8ab13657e136755c1885cf8fde7e'
    foreach ($tip in $Heads) {
        Invoke-BaselineGit $Repository merge-base --is-ancestor $upstream $tip
    }
    [pscustomobject]@{ Tag = 'flee'; Revision = $upstream; Version = [version]'2.0.0' }
}

function Get-NotesBaseline($Repository, $Base, $Head, $Version, $Channel) {
    if ($Channel -eq 'stable') { return $Base }

    $prefix = "v$Version-"
    $reachable = Invoke-BaselineGit $Repository tag --list --merged $Head --contains $Base.Revision "$prefix*"
    $tags = @($reachable | Where-Object { $_.Substring($prefix.Length) -cmatch '^(preview|rc)\.[1-9][0-9]*$' })
    if (!$tags.Count) { return $Base }
    if ($Channel -eq 'preview' -and ($tags -cmatch '-rc\.')) {
        throw "Cannot propose a preview after an RC of $Version."
    }

    # Discard ancestors before checking for ambiguity. A later prerelease can
    # supersede two previously incomparable tags after their branches merge.
    $refs = @($tags | ForEach-Object { "refs/tags/$_" })
    $latest = @(Invoke-BaselineGit $Repository merge-base --independent @refs)
    if ($latest.Count -ne 1) { throw "Ambiguous prerelease history for $Version ($tags)." }

    # For tags on one commit prefer RC over preview, then the largest counter.
    $sameCommit = Invoke-BaselineGit $Repository tag --list --points-at $latest[0] "$prefix*"
    $tag = $sameCommit | Where-Object { $tags -ccontains $_ } |
        Sort-Object { $_ -cmatch '-rc\.' }, { [long]$_.Split('.')[-1] } -Descending |
        Select-Object -First 1
    [pscustomobject]@{ Tag = $tag; Revision = $latest[0] }
}
