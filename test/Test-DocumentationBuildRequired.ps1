#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$selector = Join-Path $root 'tools/Test-DocumentationBuildRequired.ps1'
$sample = Join-Path $root ".scratch/site-diff-$([guid]::NewGuid())"

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c core.hooksPath=.git/no-hooks -c core.autocrlf=false @args
    if ($LASTEXITCODE) { throw "Sample command failed ($args)." }
}

function Save-Change([string[]]$Paths) {
    foreach ($path in $Paths) {
        $file = Join-Path $sample $path
        $null = New-Item -ItemType Directory -Force -Path (Split-Path $file -Parent)
        Add-Content -LiteralPath $file -Value $path
    }
    Invoke-SampleGit add -A
    Invoke-SampleGit commit -qm change
    Invoke-SampleGit rev-parse HEAD
}

function Assert-Build($Expected, $EventName, $Base, $Head) {
    $result = & $selector -Repository $sample -EventName $EventName -Base $Base -Head $Head
    if ($result -isnot [bool] -or $result -ne $Expected) {
        throw "Expected $Expected, got [$result] at $($MyInvocation.Line)"
    }
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    $start = Save-Change 'docs/site/page.md'
    $base = Save-Change 'docs/site/base-only.md'
    Invoke-SampleGit checkout -qb topic $start
    $library = Save-Change 'src/Flee/Parser.cs'
    Assert-Build $false pull_request $base $library
    Assert-Build $false push $start $library
    # A push compares both tips, including the removed base-only page.
    Assert-Build $true push $base $library
    $unrelated = Save-Change @('docs/development/releasing.md', 'docs/release-notes/next/fix.md')
    Assert-Build $false pull_request $base $unrelated
    Assert-Build $true workflow_dispatch $start $unrelated
    Assert-Build $true push ('0' * 40) $library
    Assert-Build $true push ('f' * 40) $library
    Assert-Build $true pull_request ('f' * 40) $library
    Assert-Build $true pull_request

    Invoke-SampleGit mv docs/site/page.md archived.md
    $moved = Save-Change
    Assert-Build $true pull_request $base $moved
    Assert-Build $true pull_request $base (Save-Change 'src/Flee/Parser.cs')
    $null = New-Item -ItemType Directory -Force -Path (Join-Path $sample 'docs/site')
    Invoke-SampleGit mv archived.md docs/site/page.md
    $restored = Save-Change
    Assert-Build $true push $moved $restored
    Assert-Build $false pull_request $base $restored
    Invoke-SampleGit rm -q docs/site/page.md
    Assert-Build $true push $restored (Save-Change)

    foreach ($path in 'docs/examples/language/literals.json', 'docs/site/pnpm-lock.yaml',
        '.github/workflows/ci.yml', '.github/actions/build-docs/action.yml', 'test/check-live-docs.mjs') {
        $previous = Invoke-SampleGit rev-parse HEAD
        $changed = Save-Change $path
        Assert-Build $true pull_request $previous $changed
        Assert-Build $true push $previous $changed
    }
    Write-Host 'Documentation build selection checks passed.'
} finally {
    if ((Resolve-Path -LiteralPath $sample).Path -cne $sample) { throw 'Unexpected fixture path.' }
    Remove-Item -LiteralPath $sample -Recurse -Force
}
