#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sample = Join-Path $root ".scratch/merge-message-$([guid]::NewGuid())"

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c core.hooksPath=.git/no-hooks -c core.autocrlf=false @args
    if ($LASTEXITCODE) { throw "Sample command failed ($args)." }
}

function Save-Change($Message) {
    Add-Content -LiteralPath "$sample/changes" -Value $Message
    Invoke-SampleGit add changes
    Invoke-SampleGit commit -q --cleanup=verbatim -m $Message
    Invoke-SampleGit rev-parse HEAD
}

function Get-Preview($Tip, $Subject) {
    & "$root/tools/Get-MergeMessage.ps1" -Repository $sample -Base $start -Head $Tip -Title $Subject @args
}

function Assert-Message($Actual, $Expected) {
    if ($Actual -isnot [string] -or $Actual -cne $Expected) {
        throw "Expected [$Expected], got [$Actual] at $($MyInvocation.Line)"
    }
}

function Assert-Rejected([scriptblock]$Action) {
    try { & $Action }
    catch { return }
    throw "Expected rejection at $($MyInvocation.Line)"
}

function Assert-MergeRequired($Actual) {
    if ($Actual -isnot [string] -or !$Actual.StartsWith('Merge required:')) {
        throw "Expected a merge recommendation, got [$Actual] at $($MyInvocation.Line)"
    }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    $start = Save-Change 'chore: initialize'
    Invoke-SampleGit checkout -qb topic
    $single = Save-Change 'feat: add an operator'
    # Correcting a title must be sufficient without amending the PR head.
    Assert-Rejected { Get-Preview $single 'Add an operator' }
    Assert-Rejected { Get-Preview $single 'fix: add an operator' }
    $title = 'feat: support modulo'
    Assert-Message (Get-Preview $single $title) $title

    $note = 'Release-note: MODULO supports Int64 operands.'
    $multi = Save-Change "fix: handle Int64 operands`n`nInternal details.`n`n$note`nFixes #12`nRefs #13"
    Assert-Rejected { Get-Preview $multi 'fix: handle Int64 operands' }
    $expected = "$title`n`n$note`nFixes #12`nRefs #13"
    Assert-Message (Get-Preview $multi $title) $expected

    $conflict = Save-Change "fix: handle zero`n`nRelease-note: Zero produces a diagnostic."
    Assert-MergeRequired (Get-Preview $conflict $title)

    Invoke-SampleGit checkout -qb undo $single
    Invoke-SampleGit revert --no-edit $single
    Assert-MergeRequired (Get-Preview 'HEAD' 'fix: remove the operator')

    Invoke-SampleGit checkout -qb internal $start
    $internal = Save-Change "ci: run checks`n`nRefs #232"
    Assert-Message (Get-Preview $internal 'ci: verify changes') "ci: verify changes`n`nRefs #232"

    $author = 'Co-authored-by: Tester <tester@example.invalid>'
    $signoff = 'Signed-off-by: Tester <tester@example.invalid>'
    Invoke-SampleGit checkout -qb whitespace $internal
    $spaced = Save-Change "fix: handle whitespace`n `t`n$note`nFixes #12"
    Assert-Rejected { Get-Preview $spaced 'fix: whitespace' }
    Invoke-SampleGit checkout -q internal
    $clean = Save-Change "fix: handle whitespace`n`n$note`nFixes #12`n$author`n$signoff"
    Assert-Message (Get-Preview $clean 'fix: whitespace') "fix: whitespace`n`n$note`nRefs #232`nFixes #12"
    $separated = Save-Change "fix: another change`n`nFixes #15`n`n$author"
    Assert-MergeRequired (Get-Preview $separated 'fix: whitespace')

    Invoke-SampleGit checkout -qb multiline $start
    $continued = Save-Change "fix: handle zero`n`n$note`n  More details."
    Assert-MergeRequired (Get-Preview $continued 'fix: handle zero')

    Invoke-SampleGit checkout -qb breaking $single
    $migration = 'BREAKING CHANGE: Replace Mod with MODULO.'
    $breaking = Save-Change "refactor: rename the operator`n`n$migration"
    Assert-Rejected { Get-Preview $breaking $title }
    $major = 'feat!: replace the operator'
    $message = "$major`n`n$migration"
    Assert-Message (Get-Preview $breaking $major) $message
    $alternate = Save-Change "feat!: rename`n`nBREAKING-CHANGE: Replace Mod with MODULO."
    Assert-Message (Get-Preview $alternate $major) $message
    $distinct = Save-Change "feat!: remove legacy syntax`n`nBREAKING CHANGE: Rewrite legacy expressions."
    Assert-MergeRequired (Get-Preview $distinct $major)

    # Recreate alternative squash messages on the same tree without moving a ref.
    $tree = Invoke-SampleGit rev-parse "$breaking^{tree}"
    $squash = Invoke-SampleGit commit-tree $tree -p $start -m "$major (#25)`n`n$migration`n`nCo-authored-by: Tester <tester@example.invalid>"
    Get-Preview $breaking $major -FinalCommit $squash | Out-Null
    $edited = Invoke-SampleGit commit-tree $tree -p $start -m $major
    Assert-Rejected { Get-Preview $breaking $major -FinalCommit $edited }
    $wrongParent = Invoke-SampleGit commit-tree $tree -p $single -m $message
    Assert-Rejected { Get-Preview $breaking $major -FinalCommit $wrongParent }

    Invoke-SampleGit checkout -q master
    $sync = 'chore: synchronize the release branch'
    Assert-MergeRequired (Get-Preview $multi $sync -Synchronization)
    Invoke-SampleGit merge --no-ff -q $multi -m $sync
    $merged = Invoke-SampleGit rev-parse HEAD
    $verified = 'Verified both merge parents and preserved history.'
    Assert-Message (Get-Preview $multi $sync -Synchronization -FinalCommit $merged) $verified
    Assert-Message (Get-Preview $multi $title -FinalCommit $merged) $verified
    Assert-Rejected { Get-Preview $multi $sync -Synchronization -FinalCommit $squash }

    Write-Host 'Merge message checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
