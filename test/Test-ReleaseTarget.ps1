#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$root/tools/ReleaseTarget.ps1"
$sample = Join-Path $root ".scratch/release-target-$([guid]::NewGuid())"
$remote = Join-Path $sample 'remote'
$checkout = Join-Path $sample 'checkout'
$workflows = Join-Path $remote '.github/workflows'

function Invoke-RemoteGit {
    git -C $remote -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c tag.gpgSign=false -c core.autocrlf=false -c core.hooksPath=.git/no-hooks @args
    if ($LASTEXITCODE) { throw "Git failed: $args" }
}

function Save-Change($Message) {
    Invoke-RemoteGit add -A
    Invoke-RemoteGit commit -qm $Message
    Invoke-RemoteGit rev-parse HEAD
}

function Test-Target($Revision, [switch]$Blocked) {
    try { Assert-ReleaseTarget -Repository $checkout -Remote $remote -Commit $Revision }
    catch {
        if ($Blocked -and $_.Exception.Message -like '*temporary branch*') { return }
        throw
    }
    if ($Blocked) { throw "Expected a blocked release at $($MyInvocation.Line)" }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    $null = New-Item -ItemType Directory -Path $workflows
    Invoke-RemoteGit init -q -b main
    Set-Content "$remote/README.md" 'initial'
    $noWorkflow = Save-Change 'docs: start'
    Set-Content "$workflows/ci.yml" 'old'
    $historical = Save-Change 'ci: add workflow'
    Set-Content "$workflows/ci.yml" 'current'
    Set-Content "$workflows/extra.yml" 'extra'
    $added = Save-Change 'ci: add another workflow'
    Remove-Item -LiteralPath "$workflows/extra.yml"
    $same = Save-Change 'ci: drop extra workflow'
    Set-Content "$remote/README.md" 'current'
    $tip = Save-Change 'docs: update'

    Invoke-RemoteGit branch release/2.0 $historical
    Invoke-RemoteGit tag stale $historical
    Invoke-RemoteGit clone -q --no-local $remote $checkout
    Invoke-RemoteGit branch -D release/2.0 >$null
    Invoke-RemoteGit tag -d stale >$null
    Invoke-RemoteGit update-ref refs/pull/42/head $historical

    # Stale local refs and a live PR ref cannot substitute for a live branch.
    Test-Target $tip
    Test-Target $same
    Test-Target $noWorkflow
    Test-Target $added -Blocked
    Test-Target $historical -Blocked
    Invoke-RemoteGit tag v2.0.1-rc.2 $historical
    Test-Target $historical -Blocked
    Invoke-RemoteGit branch temporary $historical
    Test-Target $historical
    Invoke-RemoteGit branch -D temporary >$null
    Test-Target $historical -Blocked
    Invoke-RemoteGit tag -d v2.0.1-rc.2 >$null
    Invoke-RemoteGit tag -a annotated -m 'reviewed source' $historical
    Test-Target $historical -Blocked
    Invoke-RemoteGit tag -d annotated >$null
    Test-Target $historical -Blocked

    # The branch advances during approval while the source tag stays in place.
    Invoke-RemoteGit tag candidate $tip
    Set-Content "$workflows/ci.yml" 'new default'
    $null = Save-Change 'ci: advance default after checkout'
    Test-Target $tip -Blocked
    if ((git -C $checkout rev-parse HEAD) -cne $tip) { throw 'Preflight moved the trusted checkout.' }

    $failed = $false
    try { Assert-ReleaseTarget -Repository $checkout -Remote "$sample/missing" -Commit $tip 2>$null }
    catch { $failed = $true }
    if (!$failed) { throw 'A missing remote must fail closed.' }
    Write-Host 'Release target checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
