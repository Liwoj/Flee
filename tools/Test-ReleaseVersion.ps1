#Requires -Version 7.0
param([Parameter(Mandatory)][string]$Version)

$ErrorActionPreference = 'Stop'
$tag = "v$Version"
$repo = "repos/$env:GITHUB_REPOSITORY"
$tags = gh api --paginate "$repo/tags?per_page=100" --jq '.[].name'
if ($LASTEXITCODE) { throw 'Cannot list repository tags.' }
if ($tag -in $tags) { throw "Tag $tag already exists." }

# Include visible drafts, which need not have a Git ref yet.
$releases = gh api --paginate "$repo/releases?per_page=100" --jq '.[].tag_name'
if ($LASTEXITCODE) { throw 'Cannot list releases.' }
if ($tag -in $releases) { throw "A draft or release already exists for $tag." }
