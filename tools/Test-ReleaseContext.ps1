#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Branch,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory)][string]$NotesRevision
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$PSScriptRoot/ReleaseSource.ps1"
. "$PSScriptRoot/ReleaseTarget.ps1"
if ($env:GITHUB_REPOSITORY -cne 'Liwoj/Flee' -or $env:GITHUB_REF -cne 'refs/heads/master' -or
    $env:GITHUB_EVENT_NAME -cne 'workflow_dispatch' -or $env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}\z' -or
    (git -C $root rev-parse HEAD) -cne $env:GITHUB_SHA) {
    throw 'Expected the trusted master workflow checkout.'
}
Assert-ReleaseSource -Repository $root -Branch $Branch -Commit $Commit -NotesRevision $NotesRevision

function Get-RepositoryData($Path) {
    $json = gh api "repos/Liwoj/Flee/$Path"
    if ($LASTEXITCODE) { throw "Cannot verify $Path." }
    $json | ConvertFrom-Json
}

# Read effective rules, including inherited rules, rather than a ruleset name.
# A branch may move while the approval job is waiting or after checkout.
function Assert-ProtectedTip($Name, $Pinned) {
    $escaped = [Uri]::EscapeDataString($Name)
    $rules = @(Get-RepositoryData "rules/branches/$escaped")
    $checks = @($rules | Where-Object {
        $_.type -ceq 'required_status_checks' -and $_.parameters.strict_required_status_checks_policy
    } | ForEach-Object { $_.parameters.required_status_checks } |
        Where-Object integration_id -eq 15368)
    $required = 'commits', 'package', 'csharp-style (ubuntu-latest)', 'csharp-style (windows-latest)',
        'test (ubuntu-latest, net10.0)', 'test (ubuntu-latest, net11.0)', 'test (windows-latest, net10.0)',
        'test (windows-latest, net11.0)', 'test (windows-latest, net48)'
    $missing = $required | Where-Object { $_ -cnotin $checks.context }
    if ($missing -or 'pull_request' -cnotin $rules.type -or 'non_fast_forward' -cnotin $rules.type -or
        'deletion' -cnotin $rules.type -or ($Name -cne 'master' -and 'creation' -cnotin $rules.type)) {
        throw "Missing release protections on $Name."
    }
    $tip = Get-RepositoryData "branches/$escaped"
    if ($tip.name -cne $Name -or !$tip.protected -or $tip.commit.sha -cnotmatch '^[a-f0-9]{40}\z') {
        throw "Expected a protected branch named $Name."
    }
    if ($tip.commit.sha -cne $Pinned) {
        $comparison = Get-RepositoryData "compare/$Pinned...$($tip.commit.sha)?per_page=1"
        if ($comparison.status -cne 'ahead' -or $comparison.merge_base_commit.sha -cne $Pinned) {
            throw "$Name no longer contains $Pinned."
        }
        Write-Host "::warning::$Name advanced to $($tip.commit.sha). Keeping $Pinned."
    }
}

Assert-ProtectedTip master $env:GITHUB_SHA
if ($Branch -cne 'master') { Assert-ProtectedTip $Branch $NotesRevision }
elseif ($NotesRevision -cne $env:GITHUB_SHA) { throw 'Master notes must match the dispatch revision.' }

Assert-ReleaseTarget -Repository $root -Remote 'https://github.com/Liwoj/Flee.git' -Commit $Commit
