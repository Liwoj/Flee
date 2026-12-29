#Requires -Version 7.4
# Run in a separate pwsh process. Use real candidate bytes and local service doubles.
param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Version,
    [switch]$SingleChannel
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Directory = (Resolve-Path $Directory).Path
$hashes = & "$root/tools/Get-CandidateHashes.ps1" -Directory $Directory -Version $Version
$fixturePackage = Join-Path $Directory "FleeNext.$Version.nupkg"
$fixtureSymbols = Join-Path $Directory "FleeNext.$Version.snupkg"
$fixtureHash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($fixturePackage)))
$env:GITHUB_EVENT_NAME = 'workflow_dispatch'
$env:GITHUB_REPOSITORY = 'Liwoj/Flee'
$env:GITHUB_REF = 'refs/heads/master'
$env:GITHUB_RUN_ID = '123'
$env:GITHUB_RUN_ATTEMPT = '1'
$env:GITHUB_SHA = 'a' * 40
$env:GH_TOKEN = $env:NUGET_USER = $env:NUGET_API_KEY = 'fake'
$env:RUNNER_TEMP = $Directory
$LASTEXITCODE = 0

$fixtureRecord = @{
    workflowRevision = $env:GITHUB_SHA; commit = 'd' * 40; version = $Version; dryRun = $false
    sourceBranch = 'release/2.0'; notesRevision = 'e' * 40
    runId = $env:GITHUB_RUN_ID; candidateId = '12'; draftId = '42'; sha256 = $hashes
}
$fixtureDraft = [pscustomobject]@{
    id = 42; tag_name = "v$Version"; target_commitish = $fixtureRecord.commit; draft = $true
    name = "FleeNext $Version"; prerelease = $Version.Contains('-')
    body = "## FleeNext $Version`n`nPříklady`n"
    assets = @(foreach ($name in $hashes.Keys) {
        [pscustomobject]@{ name = $name; digest = "sha256:$($hashes[$name])"; state = 'uploaded' }
    })
}
$notesBytes = [Text.Encoding]::UTF8.GetBytes($fixtureDraft.body)
$fixtureRecord.notesSha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($notesBytes)).ToLowerInvariant()
$fixture = @{
    approved = $false; reviewer = 'Liwoj'; environment = 'nuget'
    tag = ''; package = $false; symbols = $false; delay = 0
}
$writes = [Collections.Generic.List[string]]::new()

function Invoke-RestMethod($Uri, $Headers, $Method = 'Get', $Body, $ContentType) {
    switch ("$Method $Uri".Replace('https://api.github.com/repos/Liwoj/Flee/', '')) {
        'Get actions/runs/123/approvals' {
            if ($fixture.approved) {
                [pscustomobject]@{
                    state = 'approved'; comment = $fixture.comment; user = @{ login = $fixture.reviewer }
                    environments = @([pscustomobject]@{ name = $fixture.environment })
                }
            }
        }
        'Get releases/42' { $fixtureDraft }
        "Get git/matching-refs/tags/v$Version" {
            if ($fixture.tag) {
                [pscustomobject]@{ ref = "refs/tags/v$Version"; object = @{ sha = $fixture.tag; type = 'commit' } }
            }
        }
        'Post git/refs' {
            $writes.Add('tag')
            $ref = $Body | ConvertFrom-Json
            if ($fixture.tag -or $ref.ref -cne "refs/tags/v$Version" -or $ref.sha -cne $fixtureDraft.target_commitish) {
                throw 'Unexpected tag write.'
            }
            $fixture.tag = $ref.sha
        }
        'Patch releases/42' {
            $writes.Add('publish')
            $patch = $Body | ConvertFrom-Json
            if ($fixture.reject) { throw 'Publication failed.' }
            if ($patch.draft -ne $false -or $patch.prerelease -ne $Version.Contains('-') -or
                $patch.PSObject.Properties.Name -contains 'body') { throw 'Invalid release edit.' }
            @{ id = 42; tag_name = "v$Version"; draft = $false; prerelease = $patch.prerelease
                name = $fixtureDraft.name; target_commitish = $fixtureDraft.target_commitish
                body = if ($fixture.mutateResponse) { 'Different notes' } else { $fixtureDraft.body } }
        }
        default { throw "Unexpected GitHub request $Method $Uri" }
    }
}

# Build an independent lookup of the PDBs by content ID for the symbol server.
$pdbFiles = @{}
$zip = [IO.Compression.ZipFile]::OpenRead($fixtureSymbols)
try {
    foreach ($entry in $zip.Entries | Where-Object FullName -like 'lib/*/Flee.pdb') {
        $stream = $entry.Open()
        $copy = [IO.MemoryStream]::new()
        try { $stream.CopyTo($copy) } finally { $stream.Dispose() }
        $copy.Position = 0
        $reader = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream($copy)
        try {
            $id = [Reflection.Metadata.BlobContentId]::new($reader.GetMetadataReader().DebugMetadataHeader.Id)
            $pdbFiles[$id.Guid.ToString('N') + 'FFFFFFFF'] = $copy.ToArray()
        } finally { $reader.Dispose() }
    }
} finally { $zip.Dispose() }

function Invoke-WebRequest($Uri, $Headers, $OutFile, $TimeoutSec, [switch]$PassThru, [switch]$SkipHttpErrorCheck) {
    if ($fixture.offline) { throw 'Unexpected NuGet request after upload.' }
    switch -CaseSensitive -Wildcard ($Uri) {
        "https://www.nuget.org/api/v2/symbolpackage/FleeNext/$lookupVersion" {
            if (!$fixture.archive) { return @{ StatusCode = 404 } }
            $bytes = [IO.File]::ReadAllBytes($fixtureSymbols)
            if ($fixture.wrongArchive) { $bytes[0] = 0 }
            return @{ StatusCode = 200; RawContentStream = [IO.MemoryStream]::new($bytes) }
        }
        "https://api.nuget.org/v3-flatcontainer/fleenext/$lookupVersion/fleenext.$lookupVersion.nupkg" {
            if (!$fixture.package) { return @{ StatusCode = 404 } }
            return @{ StatusCode = 200 }
        }
        "https://api.nuget.org/v3/registration5-gz-semver2/fleenext/$lookupVersion.json" {
            if ($fixture.delay -gt 0) { $fixture.delay--; return @{ StatusCode = 404 } }
            return @{ StatusCode = 200; Content = '{"listed":true}' }
        }
        'https://symbols.nuget.org/download/symbols/Flee.pdb/*/Flee.pdb' {
            if (!$fixture.symbols) { return @{ StatusCode = 404 } }
            $bytes = $pdbFiles[$Uri.Split('/')[-2]]
            if ($fixture.wrongSymbols) { $bytes = [byte[]]@(1,2) }
            return @{ StatusCode = 200; RawContentStream = [IO.MemoryStream]::new($bytes) }
        }
        default { throw "Unexpected NuGet request $Uri" }
    }
}

function dotnet {
    if ($args[0] -ne 'nuget') { throw 'Unexpected build.' }
    switch ($args[1]) {
        'verify' {
            'Service index: https://api.nuget.org/v3/index.json'
            if ($fixture.conflict) { 'Content hash: different' } else { "Content hash: $fixtureHash" }
        }
        'push' {
            if ($args -contains '--skip-duplicate' -or $args[-1] -ne 'https://api.nuget.org/v3/index.json') { throw 'Unsafe push.' }
            $writes.Add((Split-Path $args[2] -Leaf))
            if ($args[2] -eq $fixturePackage) {
                if ($args -cnotcontains '--no-symbols') { throw 'Unexpected implicit upload.' }
                $fixture.package = $true
                if ($fixture.interrupt) { throw 'Interrupted before symbols.' }
                'Your package was pushed.'
                return
            }
            if ($args[2] -ne $fixtureSymbols) { throw 'Unexpected upload.' }
            if ($fixture.failSymbols) { return }
            'Your package was pushed.'
            $fixture.archive = $true
        }
        default { throw 'Unexpected NuGet operation.' }
    }
}
function Start-Sleep($Seconds) { throw 'Unexpected polling.' }
function Invoke-Stage($stage) {
    $env:RELEASE_MANIFEST = $fixtureRecord | ConvertTo-Json -Depth 4 -Compress
    & "$root/tools/Publish-Release.ps1" -Stage $stage -Directory $Directory 6>$null
}
function Assert-Failure($stage, $reason) {
    try { Invoke-Stage $stage }
    catch {
        if ($_.Exception.Message -notmatch $reason) { throw }
        return
    }
    throw "Expected $stage to reject $reason."
}

# Exercise URL casing independently of the stricter release manifest validation.
. "$root/tools/NuGetPublication.ps1"
$lookupVersion = '2.0.1-preview.1'
$fixture.package = $fixture.archive = $true
if ((Get-NuGetState '2.0.1-Preview.1' $fixturePackage $fixtureSymbols) -ne 'SymbolsMissing') {
    throw 'Expected a lowercase package URL and registration URL.'
}
$fixture.package = $fixture.archive = $false
$lookupVersion = $Version

$fixtureRecord.dryRun = $true
$fixtureRecord.draftId = ''
Invoke-Stage Check
Assert-Failure Plan 'Invalid release manifest'
$fixtureRecord.dryRun = $false
$fixtureRecord.draftId = '42'
$invalid = @{
    workflowRevision = 'b' * 40; commit = 'master'; sourceBranch = 'topic'; notesRevision = 'HEAD'
    notesSha256 = 'A' * 64; runId = '456'; candidateId = '0'; draftId = 42
}
foreach ($key in $invalid.Keys) {
    $previous = $fixtureRecord[$key]
    $fixtureRecord[$key] = $invalid[$key]
    Assert-Failure Plan 'Invalid release manifest'
    $fixtureRecord[$key] = $previous
}
$fixtureRecord.sha256 = @{} + $hashes
$fixtureRecord.sha256.'source.zip' = 'f' * 64
Assert-Failure Plan 'Candidate hash mismatch'
$fixtureRecord.sha256 = $hashes
Assert-Failure Plan 'must approve'
$fixture.approved = $true
$fixture.reviewer = 'other'
Assert-Failure Plan 'must approve'
$fixture.reviewer = 'Liwoj'
$fixture.environment = 'github-pages'
Assert-Failure Plan 'must approve'
$fixture.environment = 'nuget'
$reviewedBody = $fixtureDraft.body
foreach ($stage in 'Plan', 'Upload', 'Finish') {
    foreach ($empty in $null, '', " `n`t") {
        $fixtureDraft.body = $empty
        Assert-Failure $stage 'Missing release notes'
    }
    if (!$Version.Contains('-')) {
        $fixtureDraft.body = $reviewedBody.TrimEnd()
        Assert-Failure $stage 'Release notes changed'
    }
}
$fixtureDraft.body = if ($Version.Contains('-')) { 'Corrected before approval.' } else { $reviewedBody }
$fixtureDraft.target_commitish = $env:GITHUB_SHA
Assert-Failure Plan 'Draft ID'
$fixtureDraft.target_commitish = $fixtureRecord.commit
$fixtureDraft.name = 'Edited release'
Assert-Failure Plan 'Draft ID'
$fixtureDraft.name = "FleeNext $Version"
$fixtureDraft.prerelease = !$Version.Contains('-')
Assert-Failure Plan 'Draft ID'
$fixtureDraft.prerelease = $Version.Contains('-')
$fixtureDraft.tag_name = 'v9.9.9'
Assert-Failure Plan 'Draft ID'
$fixtureDraft.tag_name = "v$Version"
$fixtureDraft.id = 43
Assert-Failure Plan 'Draft ID'
$fixtureDraft.id = 42
$fixtureDraft.assets[0].digest = 'modified'
Assert-Failure Plan 'asset mismatch'
$fixtureDraft.assets[0].digest = "sha256:$($hashes[$fixtureDraft.assets[0].name])"
$fixture.tag = 'b' * 40
Assert-Failure Plan 'Conflicting tag'
$fixture.tag = $fixtureRecord.commit
Assert-Failure Plan 'existed before'
$fixture.tag = ''
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($env:UPLOAD_PLAN -ne 'Missing' -or $writes.Count) { throw 'Preflight changed state.' }
# Simulate a connection loss after the package was accepted, before symbols.
$fixture.interrupt = $true
Assert-Failure Upload 'Interrupted before symbols'
$env:UPLOAD_RESULT = 'failure'
Assert-Failure Finish 'No confirmed'
$env:GITHUB_RUN_ATTEMPT = '2'
$fixture.package = $false
Assert-Failure Plan 'uncertain'
$fixture.comment = "retry-package $Version 2"
if ((Invoke-Stage Plan) -ne 'Missing') { throw 'Expected an explicit package retry.' }
$fixture.package = $true
$fixture.conflict = $true
Assert-Failure Plan 'conflicts'
$fixture.conflict = $false
Assert-Failure Plan 'uncertain'
$fixture.comment = "retry-symbols $Version 1"
Assert-Failure Plan 'uncertain'
$fixture.comment = "retry-symbols $Version 2"
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($env:UPLOAD_PLAN -ne 'PackageOnly') { throw 'Expected a symbols-only retry.' }
$fixture.archive = $true
Assert-Failure Upload 'changed upload plan'
$fixture.archive = $false
Invoke-Stage Upload
$env:UPLOAD_RESULT = 'success'

# GitHub fails after both uploads. No public NuGet endpoint is required to finish.
$fixture.offline = $true
$fixture.reject = $true
Assert-Failure Finish 'Publication failed'
$fixture.reject = $false
$fixture.offline = $false
$env:GITHUB_RUN_ATTEMPT = '3'
$fixture.archive = $false
Assert-Failure Plan 'uncertain'
$fixture.archive = $true
$fixture.wrongArchive = $true
Assert-Failure Plan 'Conflicting symbol package'
$fixture.wrongArchive = $false
$fixture.delay = 1
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($env:UPLOAD_PLAN -ne 'Uploaded') { throw 'Retry should only publish the draft.' }
$env:UPLOAD_RESULT = 'skipped'
$fixture.offline = $true
Invoke-Stage Finish
if (($writes -join ',') -cne "tag,FleeNext.$Version.nupkg,FleeNext.$Version.snupkg,publish,publish") {
    throw "Unexpected writes $writes"
}

# A new release must not publish after only one successful upload.
$writes.Clear()
$env:GITHUB_RUN_ATTEMPT = '1'
$fixture.tag = ''
$fixture.offline = $fixture.package = $fixture.archive = $fixture.interrupt = $false
$fixture.failSymbols = $true
$env:UPLOAD_PLAN = Invoke-Stage Plan
Assert-Failure Upload 'did not confirm upload'
$env:UPLOAD_RESULT = 'failure'
Assert-Failure Finish 'No confirmed'
if (($writes -join ',') -cne "tag,FleeNext.$Version.nupkg,FleeNext.$Version.snupkg") { throw 'Unexpected partial upload.' }

# The ordinary path can finish immediately with no public listing or PDBs.
$fixture.failSymbols = $fixture.package = $false
$fixture.tag = ''
$writes.Clear()
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($Version.Contains('-')) { $fixtureDraft.body = 'Corrected after approval.' }
Invoke-Stage Upload
$env:UPLOAD_RESULT = 'success'
$fixture.offline = $true
$fixtureDraft.id = 43
Assert-Failure Finish 'Draft ID'
$fixtureDraft.id = 42
$fixture.tag = 'c' * 40
Assert-Failure Finish 'Conflicting tag'
$fixture.tag = $fixtureRecord.commit
if ($Version.Contains('-')) { $fixtureDraft.body = 'Corrected before publication.' }
Invoke-Stage Finish
if (($writes -join ',') -cne "tag,FleeNext.$Version.nupkg,FleeNext.$Version.snupkg,publish") {
    throw "Unexpected first attempt $writes"
}
$fixture.mutateResponse = $true
if ($Version.Contains('-')) { Invoke-Stage Finish }
else { Assert-Failure Finish 'Release notes changed' }
$fixture.mutateResponse = $false
$fixture.offline = $false

# Test the independent, repeatable distribution checks.
$writes.Clear()
$fixture.archive = $true
if ((Get-NuGetState $Version $fixturePackage $fixtureSymbols) -ne 'Indexing') { throw 'Expected pending listing.' }
if ((Get-NuGetState $Version $fixturePackage $fixtureSymbols) -ne 'SymbolsMissing') { throw 'Expected pending symbols.' }
$fixture.symbols = $fixture.wrongSymbols = $true
try {
    Get-NuGetState $Version $fixturePackage $fixtureSymbols
    throw 'Expected PDB mismatch.'
} catch { if ($_.Exception.Message -notmatch 'Conflicting symbols') { throw } }
$fixture.wrongSymbols = $false
if ((Get-NuGetState $Version $fixturePackage $fixtureSymbols) -ne 'Ready' -or $writes.Count) {
    throw 'Verification must succeed without writes.'
}
Write-Host "Simulated publication, recovery and distribution checks passed for $Version."

# CI normally packs a preview. Exercise the other channel with the same package
# bytes and fresh mocks. Only the simulated service paths and filenames change.
if (!$SingleChannel) {
    $otherVersion = if ($Version.Contains('-')) { $Version.Split('-')[0] } else { "$Version-rc.1" }
    $scratch = Join-Path $root '.scratch'
    $name = "publication-$([guid]::NewGuid())"
    $copyDir = New-Item -ItemType Directory -Path (Join-Path $scratch $name) -Force
    try {
        foreach ($file in $hashes.Keys) {
            $destination = Join-Path $copyDir.FullName $file.Replace($Version, $otherVersion)
            Copy-Item -LiteralPath (Join-Path $Directory $file) -Destination $destination
        }
        pwsh -NoProfile -File $PSCommandPath -Directory $copyDir.FullName -Version $otherVersion -SingleChannel
        if ($LASTEXITCODE) { throw "Publication checks failed for $otherVersion." }
    } finally {
        if ((Resolve-Path -LiteralPath $copyDir.FullName).Path -cne (Join-Path $scratch $name)) {
            throw 'Unexpected publication fixture directory.'
        }
        Remove-Item -LiteralPath $copyDir.FullName -Recurse -Force
    }
}
