#Requires -Version 7.4
# Run in a separate pwsh process. Use real candidate bytes and local service doubles.
param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Directory = (Resolve-Path $Directory).Path
$hashes = & "$root/tools/Get-CandidateHashes.ps1" -Directory $Directory -Version $Version
$fixturePackage = Join-Path $Directory "Flee.Next.$Version.nupkg"
$fixtureSymbols = Join-Path $Directory "Flee.Next.$Version.snupkg"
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
    commit = $env:GITHUB_SHA; version = $Version; dryRun = $false
    draftId = '42'; sha256 = $hashes
}
$fixtureDraft = [pscustomobject]@{
    id = 42; tag_name = "v$Version"; target_commitish = $env:GITHUB_SHA; draft = $true
    assets = @(foreach ($name in $hashes.Keys) {
        [pscustomobject]@{ name = $name; digest = "sha256:$($hashes[$name])"; state = 'uploaded' }
    })
}
$fixture = @{ approved = $false; tag = ''; package = $false; symbols = $false; delay = 0; waits = 0 }
$writes = [Collections.Generic.List[string]]::new()

function Invoke-RestMethod($Uri, $Headers, $Method = 'Get', $Body, $ContentType) {
    switch ("$Method $Uri".Replace('https://api.github.com/repos/Liwoj/Flee/', '')) {
        'Get actions/runs/123/approvals' {
            if ($fixture.approved) {
                [pscustomobject]@{ state = 'approved'; user = @{ login = 'Liwoj' }; environments = @([pscustomobject]@{ name = 'nuget' }) }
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
            if ($fixture.tag -or $ref.ref -cne "refs/tags/v$Version") { throw 'Unexpected tag write.' }
            $fixture.tag = $ref.sha
        }
        'Patch releases/42' {
            $writes.Add('publish')
            $patch = $Body | ConvertFrom-Json
            if ($fixture.reject) { throw 'Publication failed.' }
            if ($patch.draft -ne $false -or $patch.prerelease -ne $Version.Contains('-') -or
                $patch.PSObject.Properties.Name -contains 'body') { throw 'Invalid release edit.' }
            @{ id = 42; tag_name = "v$Version"; draft = $false; prerelease = $patch.prerelease }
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
    switch -CaseSensitive -Wildcard ($Uri) {
        "https://api.nuget.org/v3-flatcontainer/flee.next/$lookupVersion/flee.next.$lookupVersion.nupkg" {
            if (!$fixture.package) { return @{ StatusCode = 404 } }
            return @{ StatusCode = 200 }
        }
        "https://api.nuget.org/v3/registration5-gz-semver2/flee.next/$lookupVersion.json" {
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
                $fixture.package = $true
                throw 'Interrupted before symbols.'
            }
            if ($args[2] -ne $fixtureSymbols) { throw 'Unexpected upload.' }
            $fixture.symbols = $true
        }
        default { throw 'Unexpected NuGet operation.' }
    }
}
function Start-Sleep($Seconds) { $fixture.waits++ }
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
$fixture.package = $true
if ((Get-NuGetState '2.0.1-Preview.1' $fixturePackage $fixtureSymbols) -ne 'SymbolsMissing') {
    throw 'Expected a lowercase package URL and registration URL.'
}
$fixture.package = $false
$lookupVersion = $Version

$fixtureRecord.dryRun = $true
$fixtureRecord.draftId = ''
Invoke-Stage Check
Assert-Failure Plan 'Invalid release manifest'
$fixtureRecord.dryRun = $false
$fixtureRecord.draftId = '42'
$fixtureRecord.commit = 'b' * 40
Assert-Failure Plan 'Invalid release manifest'
$fixtureRecord.commit = $env:GITHUB_SHA
Assert-Failure Plan 'must approve'
$fixture.approved = $true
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
$fixture.tag = $env:GITHUB_SHA
Assert-Failure Plan 'existed before'
$fixture.tag = ''
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($env:UPLOAD_PLAN -ne 'Missing' -or $writes.Count) { throw 'Preflight changed state.' }
Assert-Failure Upload 'Interrupted before symbols'
$env:GITHUB_RUN_ATTEMPT = '2'
$fixture.conflict = $true
Assert-Failure Plan 'conflicts'
$fixture.conflict = $false
$env:UPLOAD_PLAN = Invoke-Stage Plan
if ($env:UPLOAD_PLAN -ne 'SymbolsMissing') { throw 'Expected a symbols-only retry.' }
Invoke-Stage Upload
$fixture.wrongSymbols = $true
Assert-Failure Finish 'Conflicting symbols'
$fixture.wrongSymbols = $false
$fixture.delay = 2
$fixture.reject = $true
Assert-Failure Finish 'Publication failed'
$fixture.reject = $false
if ((Invoke-Stage Plan) -ne 'Ready' -or $fixture.waits -ne 2) { throw 'Retry should only publish the draft.' }
Invoke-Stage Finish
if (($writes -join ',') -cne "tag,Flee.Next.$Version.nupkg,Flee.Next.$Version.snupkg,publish,publish") {
    throw "Unexpected writes $writes"
}
Write-Host 'Simulated publication and recovery checks passed.'
