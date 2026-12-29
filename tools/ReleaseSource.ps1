# Resolve only complete object IDs and fully qualified refs. The caller fetches
# full history and checks the live protection of the selected branch.
function Get-ReleaseBranchTip($Repository, $Branch) {
    if ($Branch -cnotmatch '^(master|release/[0-9]+\.[0-9]+)\z') {
        throw 'Select master or a protected release/X.Y branch.'
    }
    $shallow = git -C $Repository rev-parse --is-shallow-repository
    if ($LASTEXITCODE -or $shallow -cne 'false') { throw 'Release selection requires full history.' }
    $tip = git -C $Repository show-ref --verify --hash "refs/remotes/origin/$Branch"
    if ($LASTEXITCODE -or $tip -cnotmatch '^[0-9a-f]{40}\z') { throw "Cannot resolve origin/$Branch." }
    $tip
}

function Assert-ReleaseAncestor($Repository, $Commit, $Descendant) {
    if ($Commit -cnotmatch '^[0-9a-f]{40}\z' -or $Descendant -cnotmatch '^[0-9a-f]{40}\z') {
        throw 'Expected full lowercase release commit IDs.'
    }
    $type = git -C $Repository cat-file -t $Commit
    if ($LASTEXITCODE -or $type -cne 'commit') { throw "Expected a commit at $Commit." }
    git -C $Repository merge-base --is-ancestor $Commit $Descendant
    if ($LASTEXITCODE) { throw "$Commit is not reachable from $Descendant." }
}

function Assert-ReleaseSource {
    param(
        [Parameter(Mandatory)][string]$Repository,
        [Parameter(Mandatory)][string]$Branch,
        [Parameter(Mandatory)][string]$Commit,
        [Parameter(Mandatory)][string]$NotesRevision
    )
    $tip = Get-ReleaseBranchTip $Repository $Branch
    Assert-ReleaseAncestor $Repository $NotesRevision $tip
    Assert-ReleaseAncestor $Repository $Commit $NotesRevision
    if ($tip -cne $NotesRevision) {
        Write-Warning "origin/$Branch advanced to $tip. Keeping source $Commit and notes $NotesRevision."
    }
    if ($Commit -ceq $NotesRevision) { return }

    # Only the exact infrastructure transfer reviewed in #247 may span the
    # historical RC.2 source and the beginning of normal maintenance.
    $from = $Commit
    if ($Branch -ceq 'release/2.0' -and $Commit -ceq '0c492ea411b56fd330bf3ebcb2383f0ef942b93c') {
        $from = '91dfcf6cccf0f01145d270a6d2c1bfb8fe70bae1'
        Assert-ReleaseAncestor $Repository $Commit $from
        Assert-ReleaseAncestor $Repository $from $NotesRevision
    }
    $infrastructure = @('AGENTS.md', '.github/PULL_REQUEST_TEMPLATE.md', 'docs/release-notes/README.md',
        '.github/workflows/ci.yml', '.github/workflows/docs.yml', '.github/workflows/change-impact.yml',
        '.github/workflows/pr-title.yml')
    # Git quotes unusual paths. Reject them, symlinks and submodules. Inspect
    # both sides of moves as independent changes, including deleted paths.
    $changes = git -C $Repository -c core.quotePath=true diff --raw --no-abbrev --no-renames `
        --no-ext-diff --no-textconv --ignore-submodules=none $from $NotesRevision --
    if ($LASTEXITCODE) { throw 'Cannot compare release source and notes.' }
    foreach ($change in $changes) {
        if ($change -cnotmatch '^:(?:000000|100644|100755) (?:000000|100644|100755) [a-f0-9]{40} [a-f0-9]{40} [AMD]\t([^"]+)\z') {
            throw 'Unexpected file type or path between release source and notes.'
        }
        $path = $Matches[1]
        if ($infrastructure -ccontains $path) { continue }
        if ($path -cmatch '^docs/release-notes/(?:next/[A-Za-z0-9._-]+|[0-9]+\.[0-9]+\.[0-9]+)\.md\z') { continue }
        if ($path -cmatch '^docs/development/[A-Za-z0-9._-]+\.md\z') { continue }
        if ($path -cmatch '^docs/site/src/content/docs/(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-]+\.mdx?\z') { continue }
        throw "Unapproved change between release source and notes: $path"
    }
}

function Resolve-ReleaseSource {
    param(
        [Parameter(Mandatory)][string]$Repository,
        [string]$Branch = 'master',
        [string]$Revision = 'HEAD',
        [Parameter(Mandatory)][string]$WorkflowRevision
    )
    $master = Get-ReleaseBranchTip $Repository master
    Assert-ReleaseAncestor $Repository $WorkflowRevision $master
    # Dispatch pins master's head even when the runner starts after a push.
    $notes = if ($Branch -ceq 'master') { $WorkflowRevision } else { Get-ReleaseBranchTip $Repository $Branch }
    $number = '(?:0|[1-9][0-9]*)'
    if ($Revision -ceq 'HEAD') {
        $commit = $notes
    } elseif ($Revision -cmatch "^v$number\.$number\.$number(?:-(?:preview|rc)\.[1-9][0-9]*)?\z") {
        $tag = git -C $Repository show-ref --verify --hash "refs/tags/$Revision"
        if ($LASTEXITCODE) { throw "Cannot find release tag $Revision." }
        $commit = git -C $Repository rev-parse --verify "$tag^{commit}"
        if ($LASTEXITCODE) { throw "Cannot resolve release tag $Revision." }
    } elseif ($Revision -cmatch '^[0-9a-f]{40}\z') {
        $commit = $Revision
    } else {
        throw 'Select HEAD, a release tag, or a full lowercase commit SHA.'
    }
    Assert-ReleaseSource -Repository $Repository -Branch $Branch -Commit $commit -NotesRevision $notes
    [pscustomobject]@{
        WorkflowRevision = $WorkflowRevision
        SourceBranch = $Branch
        Commit = $commit
        NotesRevision = $notes
    }
}
