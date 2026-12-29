#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
# The expected modify/delete conflict below returns status 1.
$PSNativeCommandUseErrorActionPreference = $false
$root = Split-Path $PSScriptRoot -Parent
$sample = Join-Path $root ".scratch/baseline-$([guid]::NewGuid())"
$line = 'release/2.0'
$targets = "$sample/src/Flee/PackageValidation.targets"
$fragment = 'docs/release-notes/next/fix.md'

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c tag.gpgSign=false -c core.autocrlf=false -c core.hooksPath=.git/no-hooks @args
    if ($LASTEXITCODE) { throw "Git failed: $args" }
}

function Save-Change($Message) {
    Invoke-SampleGit add -A
    Invoke-SampleGit commit -qm $Message
    Invoke-SampleGit rev-parse HEAD
}

function Save-Pin($Version, $Name = 'FleeNext', $Extra = '') {
    Set-Content $targets @"
<Project>
    <PropertyGroup>
        <PackageValidationBaselineName>$Name</PackageValidationBaselineName>
        <PackageValidationBaselineVersion>$Version</PackageValidationBaselineVersion>
        $Extra
    </PropertyGroup>
</Project>
"@
    Save-Change 'build: update API baseline'
}

function Assert-Pin($Branch, $Commit, [switch]$Reject) {
    try { & "$root/tools/Test-ReleaseBaseline.ps1" -Repository $sample -Branch $Branch -Commit $Commit }
    catch {
        if ($Reject) { return }
        throw
    }
    if ($Reject) { throw "Expected rejection at $($MyInvocation.Line)" }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    # Borrow the upstream baseline object without sharing any release tags.
    $objects = git -C $root rev-parse --path-format=absolute --git-path objects
    if ($LASTEXITCODE) { throw 'Cannot find local Git objects.' }
    Set-Content "$sample/.git/objects/info/alternates" "$objects`n" -NoNewline -Encoding utf8NoBOM
    Invoke-SampleGit update-ref refs/heads/master f3b4fe20653f8ab13657e136755c1885cf8fde7e
    $null = New-Item -ItemType Directory -Path "$sample/src/Flee", "$sample/docs/release-notes/next"
    Set-Content "$sample/$fragment" 'original'
    $start = Save-Pin 2.0.0 Flee
    Invoke-SampleGit tag v2.0.1-rc.2
    Invoke-SampleGit branch $line
    Set-Content "$sample/$fragment" 'keep master feature'
    $master = Save-Change 'feat: add master feature'
    Invoke-SampleGit switch -q $line
    Remove-Item -LiteralPath "$sample/$fragment"
    Set-Content "$sample/src/Flee/Fix.cs" 'branch fix'
    $fix = Save-Change 'fix: correct RC regression'
    Invoke-SampleGit tag v2.0.1-rc.3
    Assert-Pin $line $fix
    Invoke-SampleGit tag v2.0.1
    Assert-Pin master $master -Reject
    Assert-Pin $line $start -Reject
    Assert-Pin $line $fix -Reject
    $updated = Save-Pin 2.0.1
    Assert-Pin $line $updated

    # Resolve a modify/delete conflict by retaining the master-only change.
    Invoke-SampleGit switch -q master
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c core.hooksPath=.git/no-hooks `
        merge --no-ff --no-commit $line >$null
    if ($LASTEXITCODE -ne 1 -or (Invoke-SampleGit diff --name-only --diff-filter=U) -cne $fragment) {
        throw 'Expected a fragment conflict.'
    }
    Invoke-SampleGit checkout --ours -- $fragment
    $sync = Save-Change 'chore: synchronize release history'
    Assert-Pin master $sync
    if ((Invoke-SampleGit show "${sync}:$fragment") -cne 'keep master feature') { throw 'Lost master fragment.' }
    $proposal = & "$root/tools/Get-ReleaseProposal.ps1" -Repository $sample
    if ($proposal.BaseRevision -cne $fix -or $proposal.Version -cne '2.1.0' -or
        $proposal.Notes -match 'RC regression' -or $proposal.Notes -notmatch 'master feature') {
        throw 'The next release must include only the remaining master feature.'
    }

    Invoke-SampleGit tag v2.1.0
    Assert-Pin master $sync -Reject
    Assert-Pin master (Save-Pin 2.1.0 Flee) -Reject
    Assert-Pin master (Save-Pin 2.1.0-rc.1) -Reject
    (Get-Content $targets) -replace '2.1.0-rc.1', '2.1.0' -replace '<PropertyGroup>', '<PropertyGroup Condition="true">' |
        Set-Content $targets
    Assert-Pin master (Save-Change 'build: make the baseline conditional') -Reject
    Assert-Pin master (Save-Pin 2.1.0 FleeNext '<PackageValidationBaselineVersion>2.1.0</PackageValidationBaselineVersion>') -Reject
    $current = Save-Pin 2.1.0
    Assert-Pin master $current
    Set-Content "$sample/src/Flee/Another.cs" 'shared fix'
    $shared = Save-Change 'fix: correct shared bug'
    Invoke-SampleGit switch -q $line
    Invoke-SampleGit cherry-pick -x $shared
    $backport = Invoke-SampleGit rev-parse HEAD
    Assert-Pin $line $backport
    $patch = & "$root/tools/Get-ReleaseProposal.ps1" -Repository $sample
    if ($patch.Version -cne '2.0.2') { throw 'Expected maintenance patch 2.0.2.' }
    Invoke-SampleGit tag v2.0.2
    Assert-Pin $line $backport -Reject
    Assert-Pin $line (Save-Pin 2.0.2)
    Assert-Pin master $shared
    Write-Host 'Release baseline checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
