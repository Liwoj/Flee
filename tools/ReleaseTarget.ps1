# GitHub checks workflow changes when creating a release at an unreferenced SHA.
# This check supplements protected ancestry. A ref alone never authorizes a source.
function Assert-ReleaseTarget {
    param(
        [Parameter(Mandatory)][string]$Repository,
        [Parameter(Mandatory)][string]$Remote,
        [Parameter(Mandatory)][string]$Commit
    )

    if ($Commit -cnotmatch '^[0-9a-f]{40}\z') { throw 'Expected a full release commit SHA.' }
    # Read the live default and refs together. Include peeled annotated tags,
    # but never count pull request refs or stale local tracking branches.
    $refs = @(git -C $Repository ls-remote -- $Remote HEAD 'refs/heads/*' 'refs/tags/*')
    if ($LASTEXITCODE) { throw 'Cannot check live GitHub release references.' }
    $head = @($refs -cmatch '^[0-9a-f]{40}\tHEAD$')
    if ($head.Count -ne 1) { throw 'Cannot resolve the live default branch for release preparation.' }
    if ($refs -cmatch "^${Commit}\trefs/(heads|tags)/") { return }

    $default = $head[0].Substring(0, 40)
    # A queued run may not have the live default in its checkout. Fetch only
    # that commit's history without changing HEAD, tracking refs or local tags.
    git -C $Repository cat-file -e "$default^{commit}" 2>$null
    if ($LASTEXITCODE) {
        git -C $Repository fetch --quiet --no-tags --no-write-fetch-head --no-recurse-submodules -- $Remote $default
        if ($LASTEXITCODE) { throw "Cannot fetch the current default branch commit $default." }
    }

    # Compare trees directly, with renames counted as deletion plus addition.
    git -C $Repository diff --quiet --no-ext-diff --no-renames --diff-filter=AMT $default $Commit -- .github/workflows/
    if ($LASTEXITCODE -eq 1) {
        throw "Cannot publish $Commit with GITHUB_TOKEN. Workflow files differ from the default branch ($default) and no branch or tag points to the source. Create a temporary branch at $Commit and follow the recovery steps in docs/development/releasing.md."
    }
    if ($LASTEXITCODE) { throw "Cannot compare workflow files at $default and $Commit." }
}
