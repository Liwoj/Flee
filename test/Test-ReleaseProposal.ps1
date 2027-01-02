#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$proposal = "$root/tools/Get-ReleaseProposal.ps1"
$tests = Join-Path $root '.scratch/release-tests'
$sample = Join-Path $tests ([guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path $sample
Write-Host "Testing release proposals in $sample"

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false -c tag.gpgSign=false @args
    if ($LASTEXITCODE) { throw "Sample command failed ($args)." }
}

function Assert-Equal($actual, $expected) {
    if ($actual -cne $expected) { throw "Expected [$expected], got [$actual] at $($MyInvocation.Line)" }
}

function Assert-Rejected([scriptblock]$action, $pattern) {
    try { & $action }
    catch {
        if ($_.Exception.Message -notmatch $pattern) { throw }
        return
    }
    throw "Expected rejection matching '$pattern'."
}

function Get-SampleProposal {
    & $proposal -Repository $sample @args
}

function Get-SampleCiVersion($Target = 'master') {
    & "$root/tools/Get-CiPackageVersion.ps1" -Repository $sample -Target $Target
}

function Get-SamplePreview($Base, $Head = 'HEAD') {
    & "$root/tools/Get-PullRequestReleasePreview.ps1" -Repository $sample -Base $Base -Head $Head
}

# Replay the real bootstrap history locally, independent of tags created after #24.
$snapshot = 'e9f06401adc1eef7454d8879a17370554b3cef49'
Invoke-SampleGit init -q -b main
# Borrow the checkout's objects without copying its history or sharing refs.
$objects = git -C $root rev-parse --path-format=absolute --git-path objects
if ($LASTEXITCODE) { throw 'Cannot find local Git objects.' }
Set-Content -LiteralPath "$sample/.git/objects/info/alternates" -Value "$objects`n" -NoNewline -Encoding utf8NoBOM
Invoke-SampleGit update-ref refs/heads/main $snapshot
Invoke-SampleGit read-tree --reset -u $snapshot
Invoke-SampleGit config merge.autoStash false
$first = Get-SampleProposal
Assert-Equal $first.BaseRevision 'f3b4fe20653f8ab13657e136755c1885cf8fde7e'
Assert-Equal $first.BaseVersion '2.0.0'
Assert-Equal $first.TargetRevision $snapshot
Assert-Equal $first.Version '2.0.1'
Assert-Equal $first.Notes.StartsWith('## FleeNext 2.0.1') $true
Assert-Equal $first.Notes.Contains('Define the NuGet package identity') $true
Assert-Equal ([regex]::Matches($first.Notes, '(?m)^- ').Count) 13
foreach ($issue in 1,2,3,4,6,7,8,9,10,11,12,13,15,21) {
    Assert-Equal $first.Notes.Contains("[#$issue](https://github.com/Liwoj/Flee/issues/$issue)") $true
}

# Replay #73 before adding any sample tags. Its feat prefix used to force a minor bump.
$intelliSense = '2799e7cf496759252f0f1f6e3bd7693a0627a41c'
$package = Get-SampleProposal -Target $intelliSense
Assert-Equal $package.Version '2.0.1'
Assert-Equal (Get-SampleProposal -Target $intelliSense -Bump patch).Version '2.0.1'
$packaging = $package.Notes -split '\n### ' | Where-Object { $_.StartsWith("Packaging`n") }
Assert-Equal $packaging.Contains('IntelliSense') $true
Assert-Equal $packaging.Contains('[#73](https://github.com/Liwoj/Flee/issues/73)') $true

# Replay the historical RC without inheriting later tags or a newer master.
$rc1 = 'be82f6175d13b63b622a322e95e8c04c90ddadd6'
$candidate = '0c492ea411b56fd330bf3ebcb2383f0ef942b93c'
Invoke-SampleGit tag -a v2.0.1-rc.1 $rc1 -m candidate
$rc2 = Get-SampleProposal -Channel rc -Target $candidate
Assert-Equal $rc2.Version '2.0.1-rc.2'
Assert-Equal $rc2.BaseRevision $first.BaseRevision
Assert-Equal $rc2.NotesBaseRevision $rc1
Assert-Equal $rc2.NotesBaseTag 'v2.0.1-rc.1'
Assert-Equal ([regex]::Matches($rc2.Notes, '/compare/').Count) 2
Assert-Equal ([regex]::Matches($rc2.Notes, '(?m)^- .*?/issues/').Count) 10
Assert-Equal $rc2.Notes.Contains('/issues/180)') $true
Assert-Equal $rc2.Notes.Contains('/issues/73)') $false
$final = Get-SampleProposal -Target $candidate
Assert-Equal $final.Version '2.0.1'
Assert-Equal $final.Notes.Contains('/issues/73)') $true

Invoke-SampleGit tag -a v2.0.1 -m stable
Assert-Equal (Get-SampleProposal).Bump 'none'
foreach ($type in 'test', 'ci', 'docs', 'build') {
    Invoke-SampleGit commit -q --allow-empty -m "${type}: routine update"
}
$empty = Get-SampleProposal
Assert-Equal $empty.Version $null
Assert-Equal (Get-SampleCiVersion) '2.0.2-preview.1'
Assert-Equal $empty.Notes ''
Assert-Equal (Get-SamplePreview v2.0.1).Contains('adds no release notes') $true
Assert-Rejected { Get-SampleProposal -Bump patch } 'No releasable'

Invoke-SampleGit commit -q --allow-empty -m 'build(package): ship sources'
Assert-Equal (Get-SampleProposal).Version '2.0.2'
Invoke-SampleGit tag v2.0.2
Invoke-SampleGit commit -q --allow-empty -m 'Fix: change binding internals' -m 'See #41 and upstream/repo#91.' `
    -m "Release-note: Correct the result of GetType().`nFixes #42`nFixes #43`nRefs #41`nRefs #44"
$preview = Get-SampleProposal -Channel preview
Assert-Equal $preview.Version '2.0.3-preview.1'
Assert-Equal (Get-SampleCiVersion) '2.0.3-preview.1'
Assert-Equal $preview.Notes.Contains('Correct the result of GetType().') $true
Assert-Equal $preview.Notes.Contains('binding internals') $false
Assert-Equal $preview.Notes.Contains('/issues/91') $false
foreach ($issue in 41,42,43,44) {
    Assert-Equal ([regex]::Matches($preview.Notes, "/issues/$issue\)").Count) 1
}
Assert-Equal (Get-SampleProposal -Bump minor -Channel preview).Version '2.1.0-preview.1'

$pr = Get-SamplePreview v2.0.2
Assert-Equal $pr.Contains('before PR | No release') $true
Assert-Equal $pr.Contains('after PR | 2.0.3') $true
Assert-Equal $pr.Contains('Correct the result of GetType().') $true
Assert-Equal $pr.Contains('/issues/42') $true
Assert-Equal $pr.Contains('patch | Included') $true
Assert-Equal $pr.Contains('Ship sources') $false

Invoke-SampleGit tag v2.0.3-preview.1
Invoke-SampleGit commit -q --allow-empty -m 'perf: reduce allocations'
$second = Get-SampleProposal -Channel preview
Assert-Equal $second.Version '2.0.3-preview.2'
Assert-Equal $second.Notes.Contains('Correct the result') $false
Assert-Equal $second.Notes.Contains('Reduce allocations') $true
Invoke-SampleGit tag v2.0.3-preview.2
$promotion = Get-SampleProposal -Channel rc
Assert-Equal $promotion.Version '2.0.3-rc.1'
Assert-Equal $promotion.NotesBaseTag 'v2.0.3-preview.2'
Assert-Equal $promotion.Notes.Contains('No source changes') $true
Assert-Equal $promotion.Notes.Contains('[Changes since') $false
Assert-Equal $promotion.Notes.Contains('[All changes since 2.0.2]') $true
Invoke-SampleGit tag v2.0.3-rc.1
Invoke-SampleGit tag v2.0.3-rc.10
Invoke-SampleGit tag v2.0.3-rc.9
$next = Get-SampleProposal -Channel rc
Assert-Equal $next.Version '2.0.3-rc.11'
Assert-Equal $next.NotesBaseTag 'v2.0.3-rc.10'
Assert-Rejected { Get-SampleProposal -Channel preview } 'preview'
$stable = Get-SampleProposal
Assert-Equal $stable.Version '2.0.3'
Assert-Equal $stable.BaseVersion '2.0.2'
Assert-Equal $stable.Notes.Contains('Correct the result') $true
Assert-Equal $stable.Notes.Contains('Reduce allocations') $true
Assert-Equal $stable.Notes.Contains('Ship sources') $false

Invoke-SampleGit tag v2.0.3
Invoke-SampleGit commit -q --allow-empty -m 'feat(parser): add an operator'
$feature = Invoke-SampleGit rev-parse HEAD
Invoke-SampleGit commit -q --allow-empty -m 'fix: handle whitespace'
Assert-Equal (Get-SampleProposal).Version '2.1.0'
Assert-Equal (Get-SampleCiVersion) '2.1.0-preview.1'
Assert-Rejected { Get-SampleProposal -Bump patch } 'required minor'
Invoke-SampleGit commit -q --allow-empty -m 'docs: change syntax' -m 'BREAKING CHANGE: Replace old operators.'
$breaking = Get-SampleProposal
Assert-Equal $breaking.Version '3.0.0'
Assert-Equal (Get-SampleCiVersion) '3.0.0-preview.1'
$pin = "$sample/src/Flee/PackageValidation.targets"
$null = New-Item -ItemType Directory -Force (Split-Path $pin)
Set-Content $pin '<Project><PropertyGroup><PackageValidationBaselineVersion>2.0.3</PackageValidationBaselineVersion></PropertyGroup></Project>'
Assert-Equal (Get-SampleCiVersion release/2.0) '2.0.4-preview.1'
Remove-Item -LiteralPath $pin
Assert-Equal $breaking.Notes.Contains('Replace old operators.') $true
Assert-Rejected { Get-SampleProposal -Bump minor } 'required major'
$pr = Get-SamplePreview $feature
Assert-Equal $pr.Contains('raises the minimum release from minor to major') $true
Assert-Equal $pr.Contains('Replace old operators.') $true
Assert-Equal $pr.Contains('Release notes added | 2') $true
Assert-Equal $pr.Contains('Add an operator') $false
$patch = Get-SamplePreview $feature 'HEAD~1'
Assert-Equal $patch.Contains('after PR | 2.1.0') $true
Assert-Equal $patch.Contains('required by this PR | patch') $true

Invoke-SampleGit tag v3.0.0
Invoke-SampleGit commit -q --allow-empty -m 'fix!: remove legacy syntax' -m "Release-note: Remove legacy syntax.`nFixes #55"
Assert-Equal (Get-SampleProposal).Version '4.0.0'
Assert-Equal (Get-SampleProposal -Target $feature).Version '2.1.0'
foreach ($channel in 'stable', 'preview', 'rc') {
    Assert-Rejected { Get-SampleProposal -Target $feature -Bump major -Channel $channel } 'already exists'
}
Invoke-SampleGit tag v4.0.0
Invoke-SampleGit commit -q --allow-empty -m 'perf: reduce memory use'
Assert-Equal (Get-SampleProposal).Version '4.0.1'

# A branch that diverged before the latest stable tag uses the target's baseline.
Invoke-SampleGit checkout -q --detach v2.0.3
Invoke-SampleGit commit -q --allow-empty -m 'feat: add a new operator'
Invoke-SampleGit commit -q --allow-empty -m 'test: cover a | b'
$pr = Get-SamplePreview main
Assert-Equal $pr.Contains('before PR | 4.0.1') $true
Assert-Equal $pr.Contains('after PR | 4.1.0') $true
Assert-Equal $pr.Contains('cover a &#124; b') $true
Assert-Equal $pr.Contains('Internal |') $true
Assert-Equal $pr.Contains('Reduce memory use') $false

# Use real file changes so the inverse can be checked independently of the message.
function Add-SampleChange($Path, $Message) {
    Set-Content -LiteralPath (Join-Path $sample $Path) -Value $Message -NoNewline
    Invoke-SampleGit add -- $Path
    Invoke-SampleGit commit -q -m $Message
    Invoke-SampleGit rev-parse HEAD
}

function Undo-SampleChange($Id) {
    Invoke-SampleGit revert --no-commit $Id
    Invoke-SampleGit commit -q -m 'revert: withdraw a change' -m "This reverts commit $Id."
    Invoke-SampleGit rev-parse HEAD
}

Invoke-SampleGit checkout -q --detach v4.0.0
$operator = Add-SampleChange 'new operator.txt' 'feat: add modulo'
Invoke-SampleGit tag v4.1.0-preview.1
$fix = Add-SampleChange 'spaces.txt' "fix: adjust whitespace scanner`n`nRelease-note: Preserve spaces"
$minor = Get-SampleProposal -Channel preview
Assert-Equal $minor.Version '4.1.0-preview.2'
Assert-Equal $minor.Notes.Contains('Add modulo') $false
Assert-Equal $minor.Notes.Contains('Preserve spaces') $true
$withdrawal = Undo-SampleChange $operator
$patch = Get-SampleProposal
Assert-Equal $patch.Version '4.0.1'
Assert-Equal (Get-SampleCiVersion) '4.0.1-preview.1'
Assert-Equal $patch.Notes.Contains('Preserve spaces') $true
Assert-Equal $patch.Notes.Contains('Add modulo') $false
Assert-Equal (Get-SamplePreview $fix).Contains('after PR | 4.0.1') $true
Invoke-SampleGit tag v4.0.1-preview.1
$null = Undo-SampleChange $fix
Assert-Equal (Get-SampleProposal).Version $null
Assert-Equal (Get-SamplePreview $withdrawal).Contains('after PR | No release') $true
$null = Add-SampleChange 'nested.txt' 'fix: resolve nested calls'
$delta = Get-SampleProposal -Channel preview
Assert-Equal $delta.Version '4.0.1-preview.2'
Assert-Equal $delta.NotesBaseTag 'v4.0.1-preview.1'
Assert-Equal $delta.Notes.Contains('Reverted changes') $true
Assert-Equal $delta.Notes.Contains('Reverted Preserve spaces') $true
Assert-Equal $delta.Notes.Contains('whitespace scanner') $false
Assert-Equal $delta.Notes.Contains('Resolve nested calls') $true
Assert-Equal (Get-SampleProposal).Notes.Contains('Reverted changes') $false

# Resuming 4.1 after shipping 4.0.1 reserves the old number without using its
# preview as a comparison base.
$nested = Invoke-SampleGit rev-parse HEAD
Invoke-SampleGit tag v4.0.1
$null = Add-SampleChange 'future.txt' 'feat: add a different operator'
$resumed = Get-SampleProposal -Channel preview
Assert-Equal $resumed.Version '4.1.0-preview.2'
Assert-Equal $resumed.NotesBaseRevision $nested
Assert-Equal $resumed.Notes.Contains('Resolve nested calls') $false

# A revert of a revert restores the original breaking classification.
$breaking = Add-SampleChange 'legacy.txt' 'feat!: remove legacy calls'
$removed = Undo-SampleChange $breaking
Assert-Equal (Get-SampleProposal).Version '4.1.0'
$null = Undo-SampleChange $removed
$restored = Get-SampleProposal
Assert-Equal $restored.Version '5.0.0'
Assert-Equal $restored.Notes.Contains('Remove legacy calls') $true
$restorePreview = Get-SamplePreview $removed
Assert-Equal $restorePreview.Contains('after PR | 5.0.0') $true
Assert-Equal $restorePreview.Contains('Remove legacy calls') $true
Assert-Equal $restorePreview.Contains('Reverted changes') $false

# An inverse of a published feature requires a separate compatibility decision.
Invoke-SampleGit tag v5.0.0
$null = Undo-SampleChange $breaking
Assert-Rejected { Get-SampleProposal } 'revert'
Invoke-SampleGit checkout -q --detach v5.0.0
$addition = Add-SampleChange 'partial.txt' 'feat: support optional arguments'
Set-Content -LiteralPath (Join-Path $sample 'partial.txt') -Value 'partial'
Invoke-SampleGit add -- partial.txt
Invoke-SampleGit commit -q -m 'revert: only part of the change' -m "This reverts commit $addition."
Assert-Rejected { Get-SampleProposal } 'revert'

# Both branches reserve numbers, but only reachable notes are eligible.
Invoke-SampleGit checkout -q --detach v5.0.0
$internal = Add-SampleChange 'internal.txt' 'test: internal test only'
$left = Add-SampleChange 'left.txt' 'fix: handle left operand'
Invoke-SampleGit tag v5.0.1-preview.1
$null = Undo-SampleChange $internal
$internalDelta = Get-SampleProposal -Channel preview
Assert-Equal $internalDelta.Notes.Contains('Reverted changes') $false
Assert-Equal $internalDelta.Notes.Contains('internal test only') $false
Invoke-SampleGit checkout -q --detach v5.0.0
$null = Add-SampleChange 'right.txt' 'fix: handle right operand'
Invoke-SampleGit tag v5.0.1-preview.2
$fork = Get-SampleProposal -Channel preview -Target $left
Assert-Equal $fork.Version '5.0.1-preview.3'
Assert-Equal $fork.NotesBaseTag 'v5.0.1-preview.1'
Invoke-SampleGit merge -q --no-edit $left
Assert-Rejected { Get-SampleProposal -Channel preview } 'ambiguous'
Invoke-SampleGit tag v5.0.1-preview.3
Assert-Equal (Get-SampleProposal -Channel rc).NotesBaseTag 'v5.0.1-preview.3'

Write-Host 'Release proposal checks passed.'
