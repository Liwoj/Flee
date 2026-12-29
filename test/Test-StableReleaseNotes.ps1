#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$reader = Join-Path $root 'tools/Get-StableReleaseNotes.ps1'
$sample = Join-Path $root ".scratch/stable-notes-$([guid]::NewGuid())"
$path = 'docs/release-notes/2.1.0.md'
$file = Join-Path $sample $path
$next = Join-Path $sample 'docs/release-notes/next'

function Invoke-SampleGit {
    git -C $sample -c user.name=Tester -c user.email=test@example.invalid -c commit.gpgSign=false `
        -c tag.gpgSign=false -c core.autocrlf=false -c core.hooksPath=.git/no-hooks @args
    if ($LASTEXITCODE) { throw "Sample command failed ($args)." }
}

function Save-SampleCommit($Message) {
    Invoke-SampleGit add -A
    Invoke-SampleGit commit -q -m $Message
    Invoke-SampleGit rev-parse HEAD
}

function Assert-Equal($Actual, $Expected) {
    if ($Actual -cne $Expected) { throw "Expected [$Expected], got [$Actual] at $($MyInvocation.Line)" }
}

function Read-SampleNotes($Revision, $Version = '2.1.0') {
    & $reader -Repository $sample -Version $Version -SourceRevision $source -NotesRevision $Revision
}

function Assert-Rejected([scriptblock]$Action) {
    try { & $Action }
    catch { return }
    throw "Expected rejection at $($MyInvocation.Line)"
}

$null = New-Item -ItemType Directory -Path $sample
try {
    Invoke-SampleGit init -q -b master
    $null = New-Item -ItemType Directory -Path $next
    Set-Content "$next/modulo.md" '- Support MODULO.' -NoNewline
    Set-Content "$next/experimental.md" '- Support experimental syntax.' -NoNewline
    $null = Save-SampleCommit 'feat: add operators'
    Invoke-SampleGit tag v2.1.0-preview.1
    Set-Content "$sample/operator.txt" 'Support Int64 operands' -NoNewline
    $null = Save-SampleCommit 'fix: handle Int64 in preview'
    Remove-Item -LiteralPath "$next/experimental.md"
    $source = Save-SampleCommit 'revert: withdraw experimental syntax'
    Invoke-SampleGit tag v2.1.0-rc.1
    Invoke-SampleGit branch release/2.1

    Set-Content "$next/future.md" '- A later feature.' -NoNewline
    $master = Save-SampleCommit 'feat: add another feature on master'
    Invoke-SampleGit checkout -q release/2.1

    # A human consolidates the fragments after RC. Preserve the exact bytes,
    # including non-ASCII text and the absence of a trailing newline.
    $document = "## FleeNext 2.1.0`n`nNo source changes since v2.1.0-rc.1.`n`n- MODULO accepts integers (−5, 2)."
    Set-Content -LiteralPath $file -Value $document -NoNewline -Encoding utf8NoBOM
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    Remove-Item -LiteralPath "$next/modulo.md"
    $final = Save-SampleCommit 'docs: finalize stable release notes'
    Set-Content -LiteralPath $file -Value 'Uncommitted edits'
    $result = Read-SampleNotes $final
    Assert-Equal $result.Version '2.1.0'
    Assert-Equal $result.NotesRevision $final
    Assert-Equal $result.Notes $document
    Assert-Equal $result.Sha256 $hash
    Invoke-SampleGit tag -a reviewed -m reviewed $final
    $tagObject = Invoke-SampleGit rev-parse refs/tags/reviewed
    Assert-Rejected { Read-SampleNotes $tagObject }
    Assert-Rejected { Read-SampleNotes ($final.ToUpperInvariant()) }
    foreach ($invalidSource in $tagObject, $source.ToUpperInvariant()) {
        Assert-Rejected { & $reader -Repository $sample -Version '2.1.0' -SourceRevision $invalidSource -NotesRevision $final }
    }
    Assert-Rejected { Read-SampleNotes $source }
    Assert-Rejected { Read-SampleNotes $final '2.1' }
    Assert-Rejected { Read-SampleNotes $final '../2.1.0' }

    Invoke-SampleGit restore -- $path
    Invoke-SampleGit checkout -q master
    Invoke-SampleGit merge -q --no-ff --no-edit release/2.1
    Assert-Equal (Test-Path "$next/future.md") $true
    Assert-Equal (Test-Path "$next/modulo.md") $false
    Assert-Equal (Read-SampleNotes $final).Notes $document
    # The document exists on release/2.1, but master had already diverged.
    Assert-Rejected { & $reader -Repository $sample -Version '2.1.0' -SourceRevision $master -NotesRevision $final }

    Invoke-SampleGit checkout -q release/2.1
    $windowsText = $document.Replace("`n", "`r`n") + "`r`n"
    Set-Content -LiteralPath $file -Value $windowsText -NoNewline
    $windows = Save-SampleCommit 'docs: preserve Windows line endings'
    Assert-Equal (Read-SampleNotes $windows).Notes $windowsText
    Set-Content -LiteralPath $file -Value " `n`t" -NoNewline
    $blank = Save-SampleCommit 'docs: blank document'
    Assert-Rejected { Read-SampleNotes $blank }
    foreach ($bytes in ([byte[]](0xff, 0x41), [byte[]](0xef, 0xbb, 0xbf, 0x41), [byte[]](0x41, 0))) {
        [IO.File]::WriteAllBytes($file, $bytes)
        $invalid = Save-SampleCommit 'docs: malformed UTF-8, BOM or NUL'
        Assert-Rejected { Read-SampleNotes $invalid }
    }
    # A missing file alone must not be the reason an invalid version fails.
    Set-Content "$sample/docs/release-notes/2.1.0-rc.1.md" $document -NoNewline
    $wrongVersion = Save-SampleCommit 'docs: prerelease document'
    Assert-Rejected { Read-SampleNotes $wrongVersion '2.1.0-rc.1' }
    # Write a symbolic link into the index without requiring symlink privileges.
    $blob = Invoke-SampleGit rev-parse "${final}:$path"
    Invoke-SampleGit update-index --add --cacheinfo "120000,$blob,$path"
    Invoke-SampleGit commit -q -m 'docs: symbolic link instead of a regular document'
    $link = Invoke-SampleGit rev-parse HEAD
    Assert-Rejected { Read-SampleNotes $link }
    Set-Content -LiteralPath "$sample/.git/shallow" -Value $source -Encoding ascii
    Assert-Rejected { Read-SampleNotes $final }
    Write-Host 'Stable release note checks passed.'
} finally {
    Remove-Item -LiteralPath $sample -Recurse -Force
}
