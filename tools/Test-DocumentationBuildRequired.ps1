#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$EventName,
    [string]$Base,
    [string]$Head,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
if ($EventName -notin 'pull_request', 'push') { return $true }
foreach ($sha in $Base, $Head) {
    if ($sha -cnotmatch '^[a-f0-9]{40}\z' -or $sha -eq ('0' * 40)) { return $true }
}

# Include external inputs read by check-output.mjs and docs-release.test.mjs.
# The site subtree includes the pinned tools, workspace policy and lockfile.
$paths = @(
    'docs/site/', 'docs/examples/', 'docs/licenses/', 'docs/development/pages.json',
    'LICENSE', 'LICENSES/', 'NOTICE.md', '.gitattributes', '.npmrc', 'pnpm-workspace.yaml',
    '.github/actions/build-docs/', '.github/workflows/ci.yml', '.github/workflows/docs.yml',
    '.github/workflows/pages.yml', '.github/workflows/release.yml', '.github/workflows/verify-release.yml',
    'tools/docs-release.mjs', 'tools/Test-DocumentationBuildRequired.ps1',
    'test/docs-release.test.mjs', 'test/check-live-docs.mjs', 'test/Test-DocumentationPackage.ps1',
    'test/Test-DocumentationBuildRequired.ps1', 'test/Test-PublishedRelease.ps1',
    'test/Test-PagesVerification.ps1', 'docs/development/release-records/'
)

# A PR starts at its merge base. A push compares the exact old and new trees.
# Treat renames as deletion plus addition so moves out of scope still count.
if ($EventName -eq 'pull_request') {
    $bases = @(git -C $Repository merge-base --all $Base $Head 2>$null)
    if ($LASTEXITCODE -or $bases.Count -ne 1) {
        Write-Warning 'No unique merge base. Running both site builds.'
        return $true
    }
    $Base = $bases[0]
}
$changed = git -C $Repository diff --no-ext-diff --no-textconv --no-renames --name-only -z $Base $Head -- @paths 2>$null
if ($LASTEXITCODE) {
    Write-Warning 'Cannot compare site inputs. Running both site builds.'
    return $true
}
return [bool]$changed
