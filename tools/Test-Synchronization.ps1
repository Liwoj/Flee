#Requires -Version 7.0
param(
    [Parameter(Mandatory)]$PullRequest,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$base = $PullRequest.base
$head = $PullRequest.head
if ($base.ref -cnotmatch '^(master|release/[0-9]+\.[0-9]+)$') {
    throw 'Target master or a supported release/X.Y branch.'
}
if (!$head.repo.full_name -or !$base.repo.full_name) { throw 'Missing PR repository identity.' }
if ($head.repo.full_name -ne $base.repo.full_name) { return $false }
if ($head.ref -cmatch '^(master|release/.*)$') {
    throw 'Use a short-lived topic branch for fixes or sync/X.Y for synchronization.'
}
if ($head.ref -cnotmatch '^sync/') { return $false }
if ($base.ref -cne 'master' -or $head.ref -cnotmatch '^sync/([0-9]+\.[0-9]+)$') {
    throw 'Use sync/X.Y only for synchronization into master.'
}
$line = $Matches[1]
foreach ($sha in $base.sha, $head.sha) {
    if ($sha -cnotmatch '^[a-f0-9]{40}\z') { throw 'Expected full PR commit IDs.' }
}
# The PR head must join the two tips, without updating the maintenance branch.
$release = git -C $Repository rev-parse --verify --quiet "refs/remotes/origin/release/$line^{commit}"
if ($LASTEXITCODE) { throw "Cannot resolve origin/release/$line." }
$parents = git -C $Repository show -s --format=%P $head.sha
if ($LASTEXITCODE -or $parents -cne "$($base.sha) $release") {
    throw "Rebuild sync/$line from the current master with git merge --no-ff origin/release/$line."
}
$pending = git -C $Repository rev-list --count "$($base.sha)..$release"
if ($LASTEXITCODE -or $pending -eq '0') { throw "No new release/$line history to synchronize." }
return $true
