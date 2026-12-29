#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sample = Join-Path $root ".scratch/sync-$([guid]::NewGuid())"
function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false @args
    if ($LASTEXITCODE) { throw "Git failed: $args" }
}

function Assert-Decision($Expected, $Target, $Source, $Tip, $Owner = 'Liwoj/Flee', $BaseTip = $master) {
    $pr = @{
        base = @{ ref = $Target; sha = $BaseTip; repo = @{ full_name = 'Liwoj/Flee' } }
        head = @{ ref = $Source; sha = $Tip; repo = @{ full_name = $Owner } }
    }
    try { $actual = & "$root/tools/Test-Synchronization.ps1" -Repository $sample -PullRequest $pr }
    catch {
        if ($Expected -eq 'reject') { return }
        throw
    }
    if ($actual -isnot [bool] -or $Expected -ne $actual) { throw "Unexpected decision: $($MyInvocation.Line)" }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    $tree = Invoke-SampleGit write-tree
    $start = Invoke-SampleGit commit-tree $tree -m 'chore: start'
    $master = Invoke-SampleGit commit-tree $tree -p $start -m 'feat: next version'
    $release = Invoke-SampleGit commit-tree $tree -p $start -m 'fix: backport'
    Invoke-SampleGit update-ref refs/remotes/origin/release/2.0 $release
    $sync = Invoke-SampleGit commit-tree $tree -p $master -p $release -m 'chore: synchronize'
    Assert-Decision $true master sync/2.0 $sync
    $reversed = Invoke-SampleGit commit-tree $tree -p $release -p $master -m 'chore: reversed parents'
    $followUp = Invoke-SampleGit commit-tree $tree -p $sync -m 'fix: unrelated change'
    $advanced = Invoke-SampleGit commit-tree $tree -p $master -m 'feat: newer development'
    Assert-Decision reject master sync/2.0 $reversed
    Assert-Decision reject master sync/2.0 $followUp
    Assert-Decision reject master sync/2.0 $sync -BaseTip $advanced
    Assert-Decision reject master sync/9.9 $sync
    Assert-Decision $false master topic $sync
    Assert-Decision $false release/2.0 topic $release
    Assert-Decision $false master sync/2.0 $sync 'fork/Flee'
    Assert-Decision reject master sync/2.0 $release
    Assert-Decision reject master release/2.0 $release
    Assert-Decision reject release/2.0 master $master
    Assert-Decision reject release/2.0 sync/2.0 $sync
    Assert-Decision reject release/latest topic $release
    Assert-Decision reject master sync/latest $sync
    Assert-Decision reject master sync/2.0 $sync ''
    $redundant = Invoke-SampleGit commit-tree $tree -p $master -p $start -m 'chore: redundant merge'
    Invoke-SampleGit update-ref refs/remotes/origin/release/2.0 $start
    Assert-Decision reject master sync/2.0 $redundant
    $newTip = Invoke-SampleGit commit-tree $tree -p $release -m 'fix: additional backport'
    Invoke-SampleGit update-ref refs/remotes/origin/release/2.0 $newTip
    Assert-Decision reject master sync/2.0 $sync
    Write-Host 'Synchronization checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
throw 'Intentional failure on disposable ruleset probe #231.'
