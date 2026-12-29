#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$root/tools/ReleaseSource.ps1"
$sample = Join-Path $root ".scratch/release-source-$([guid]::NewGuid())"
$branch = 'release/2.0'
$remote = "refs/remotes/origin/$branch"

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c tag.gpgSign=false -c core.autocrlf=false -c core.hooksPath=.git/no-hooks @args
    if ($LASTEXITCODE) { throw "Sample command failed ($args)." }
}

function Save-Change($Paths) {
    foreach ($path in $Paths) {
        $file = Join-Path $sample $path
        $null = New-Item -ItemType Directory -Force -Path (Split-Path $file -Parent)
        Add-Content -LiteralPath $file -Value $path
    }
    Invoke-SampleGit add -A
    Invoke-SampleGit commit -qm change
    Invoke-SampleGit rev-parse HEAD
}

function Select-Source($Revision, $Line = $branch, $Workflow = $master) {
    Resolve-ReleaseSource -Repository $sample -Branch $Line -Revision $Revision -WorkflowRevision $Workflow
}

function Assert-Rejected([scriptblock]$Action) {
    try { & $Action 2>$null }
    catch { return }
    throw "Expected rejection at $($MyInvocation.Line)"
}

function Assert-Equal($Actual, $Expected) {
    if ($Actual -cne $Expected) { throw "Expected [$Expected], got [$Actual] at $($MyInvocation.Line)" }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    $fragment = 'docs/release-notes/next/fix.md'
    $start = Save-Change @('src/Flee/Parser.cs', 'README.md', $fragment)
    Invoke-SampleGit branch $branch
    $master = Save-Change 'src/Flee/New.cs'
    Invoke-SampleGit update-ref refs/remotes/origin/master $master
    Invoke-SampleGit switch -q $branch
    $source = Save-Change 'src/Flee/Parser.cs'
    Invoke-SampleGit tag v2.0.1-preview.1
    Invoke-SampleGit tag -a v2.0.1-rc.1 -m candidate
    Invoke-SampleGit tag v2.0.1
    Invoke-SampleGit rm -q $fragment
    $notes = Save-Change @('AGENTS.md', '.github/workflows/ci.yml', 'docs/release-notes/2.0.1.md',
        'docs/site/src/content/docs/start/page.mdx')
    Invoke-SampleGit update-ref $remote $notes
    Assert-Equal (Select-Source HEAD master).Commit $master
    Assert-Equal (Select-Source HEAD).Commit $notes
    foreach ($revision in $source, 'v2.0.1-preview.1', 'v2.0.1-rc.1', 'v2.0.1') {
        $resolved = Select-Source $revision
        Assert-Equal $resolved.SourceBranch $branch
        Assert-Equal $resolved.WorkflowRevision $master
        Assert-Equal $resolved.Commit $source
        Assert-Equal $resolved.NotesRevision $notes
    }
    $tagObject = Invoke-SampleGit rev-parse refs/tags/v2.0.1-rc.1
    foreach ($invalid in $master, $tagObject, $source.Substring(0, 7), $source.ToUpperInvariant(), 'HEAD^',
        'master', 'v2.0.1-rc.0', 'v2.0.1-rc.1~1', 'refs/tags/v2.0.1', 'v2.0.2', '--all') {
        Assert-Rejected { Select-Source $invalid }
    }
    foreach ($invalid in 'release/2.x', 'release/2.0~1', 'release/9.9', 'Master', 'topic', 'refs/heads/master') {
        Assert-Rejected { Select-Source HEAD $invalid }
    }
    Assert-Rejected { Select-Source HEAD $branch $source }
    Assert-Rejected { Select-Source $start } # Reachable, but predates a source fix.
    Assert-Rejected { Select-Source $source master }

    # Branch movement after approval cannot authorize a different source or notes.
    $next = Save-Change 'src/Flee/Later.cs'
    Invoke-SampleGit update-ref $remote $next
    Assert-ReleaseSource -Repository $sample -Branch $branch -Commit $source -NotesRevision $notes `
        -WarningVariable movement -WarningAction SilentlyContinue
    if ("$movement" -notlike "*$next*") { throw 'Expected a warning identifying the new tip.' }
    Assert-Rejected { Select-Source $source }
    Invoke-SampleGit update-ref $remote $source
    Assert-Rejected { Assert-ReleaseSource -Repository $sample -Branch $branch -Commit $source -NotesRevision $notes }
    $dispatch = Resolve-ReleaseSource -Repository $sample -WorkflowRevision $start -WarningAction SilentlyContinue
    Assert-Equal $dispatch.Commit $start
    Assert-Equal $dispatch.NotesRevision $start

    # Exercise each forbidden change independently of any earlier rejected delta.
    foreach ($path in 'Directory.Build.props', 'test/Build-Package.ps1',
        '.github/workflows/unknown.yml', '.github/workflows/release.yml', 'tools/Publish-Release.ps1',
        'docs/site/package.json', 'tools/ReleaseSource.ps1') {
        $before = Invoke-SampleGit rev-parse HEAD
        $tip = Save-Change $path
        Invoke-SampleGit update-ref $remote $tip
        Assert-Rejected { Select-Source $before }
    }
    # The candidate cannot approve itself by expanding its own path list.
    $before = $tip
    $null = New-Item -ItemType Directory -Force "$sample/docs/development"
    Add-Content "$sample/docs/development/release-2.0-bootstrap.txt" 'README.md'
    $tip = Save-Change 'README.md'
    Invoke-SampleGit update-ref $remote $tip
    Assert-Rejected { Select-Source $before }
    Invoke-SampleGit mv README.md docs/development/readme.md
    $moved = Save-Change
    Invoke-SampleGit update-ref $remote $moved
    Assert-Rejected { Select-Source $tip }

    # Create a Git symlink without needing Windows symlink privileges.
    $blob = Invoke-SampleGit rev-parse HEAD:AGENTS.md
    Invoke-SampleGit update-index --cacheinfo "120000,$blob,AGENTS.md"
    Invoke-SampleGit commit -qm symlink
    Invoke-SampleGit update-ref $remote HEAD
    Assert-Rejected { Select-Source $moved }
    Write-Host 'Release source checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
