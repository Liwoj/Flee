#Requires -Version 7.0
# Run in a separate pwsh process. All GitHub calls below are local doubles.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path $root ".scratch/draft-tests/$([guid]::NewGuid())"
$directory = Join-Path $work 'package'
$null = New-Item $directory -ItemType Directory
$notes = Join-Path $work 'notes.md'
'First preview' | Set-Content $notes -NoNewline
$version = '2.0.1-preview.1'
$names = "FleeNext.$version.nupkg", "FleeNext.$version.snupkg", 'source.zip'
foreach ($name in $names) { $name | Set-Content (Join-Path $directory $name) }

$env:GITHUB_REPOSITORY = 'Liwoj/Flee'
$env:GITHUB_EVENT_NAME = 'workflow_dispatch'
$env:GITHUB_REF = 'refs/heads/master'
$env:GITHUB_SHA = 'a' * 40
$source = 'b' * 40
Write-Host 'Using a simulated GitHub API.'
$env:GH_TOKEN = 'fake'
$LASTEXITCODE = 0
$requests = [Collections.Generic.List[string]]::new()
function gh {
    if ($args[0] -ne 'api' -or $args[1] -ne '--paginate') { throw 'Unexpected CLI call.' }
    switch -Wildcard ($args[2]) {
        '*/tags?*' { 'flee'; if ($collision -eq 'tag') { "v$version" } }
        '*/releases?*' { if ($collision -eq 'draft') { "v$version" } }
        default { throw 'Unexpected API endpoint.' }
    }
}

function Invoke-RestMethod($Method, $Uri, $Headers, $ContentType, $Body, $InFile) {
    $requests.Add($Uri)
    if ($Method -ne 'Post') { throw 'Unexpected HTTP method.' }
    if ($Uri -eq 'https://api.github.com/repos/Liwoj/Flee/releases') {
        $request = $Body | ConvertFrom-Json
        if (!$request.draft -or $request.prerelease -ne $version.Contains('-') -or $request.tag_name -cne "v$version" -or
            $request.name -cne "FleeNext $version" -or
            $request.body -cne $expectedBody -or $request.target_commitish -cne $source) {
            throw 'Unexpected release payload.'
        }
        return @{ id = 42; draft = $true; tag_name = $request.tag_name; target_commitish = $request.target_commitish
            name = $request.name; prerelease = $request.prerelease
            body = if ($wrongBody) { 'Altered' } else { $request.body } }
    }
    $name = Split-Path $InFile -Leaf
    if ($Uri -cne "https://uploads.github.com/repos/Liwoj/Flee/releases/42/assets?name=$name") {
        throw 'Unexpected upload target.'
    }
    $digest = (Get-FileHash $InFile).Hash.ToLowerInvariant()
    if ($corruptUpload) { $digest = 'wrong' }
    return @{ name = $name; digest = "sha256:$digest"; state = 'uploaded' }
}

$expectedBody = 'First preview'
$notesDigest = (Get-FileHash $notes).Hash.ToLowerInvariant()
$hashes = & "$root/tools/Get-CandidateHashes.ps1" -Directory $directory -Version $version
function Invoke-SampleDraft {
    & "$root/tools/New-ReleaseDraft.ps1" -Version $version -Directory $directory -Notes $notes `
        -Hashes ($hashes | ConvertTo-Json -Compress) -SourceRevision $source -NotesSha256 $notesDigest
}
function Assert-Blocked($reason, $count) {
    $requests.Clear()
    try { Invoke-SampleDraft }
    catch {
        if ($_.Exception.Message -notmatch $reason -or $requests.Count -ne $count) { throw }
        return
    }
    throw "Expected failure matching '$reason'."
}

if ((Invoke-SampleDraft) -ne 42 -or $requests.Count -ne 4) { throw 'Incomplete draft.' }
$wrongBody = $true
Assert-Blocked 'Unexpected draft response' 1
$wrongBody = $false
'Edited prerelease' | Set-Content $notes
Assert-Blocked 'Release notes changed' 0
$expectedBody | Set-Content $notes -NoNewline
$collision = 'tag'
Assert-Blocked 'Tag .* already exists' 0
$collision = 'draft'
Assert-Blocked 'draft or release already exists' 0
$collision = ''
$corruptUpload = $true
Assert-Blocked 'Failed to verify uploaded asset' 2
$corruptUpload = $false
'changed' | Set-Content (Join-Path $directory $names[0])
Assert-Blocked 'Candidate changed' 0
$env:GITHUB_REF = 'refs/heads/other'
Assert-Blocked 'requires a manual run' 0
$env:GITHUB_REF = 'refs/heads/master'
$version = '2.0.1'
$directory = Join-Path $work 'stable'
$null = New-Item $directory -ItemType Directory
foreach ($name in "FleeNext.$version.nupkg", "FleeNext.$version.snupkg", 'source.zip') {
    $name | Set-Content (Join-Path $directory $name)
}
$hashes = & "$root/tools/Get-CandidateHashes.ps1" -Directory $directory -Version $version
$expectedBody = "## FleeNext $version`n`nChanges since RC.2 — fixes.`n"
$expectedBody | Set-Content $notes -NoNewline -Encoding utf8NoBOM
Assert-Blocked 'Release notes changed' 0
$notesDigest = (Get-FileHash $notes).Hash.ToLowerInvariant()
$wrongBody = $true
Assert-Blocked 'Unexpected draft response' 1
$wrongBody = $false
if ((Invoke-SampleDraft) -ne 42) { throw 'Incomplete stable draft.' }
'Edited' | Set-Content $notes
Assert-Blocked 'Release notes changed' 0
foreach ($bytes in ([byte[]](0xff, 0x41), [byte[]](0xef, 0xbb, 0xbf, 0x41), [byte[]](0x41, 0))) {
    [IO.File]::WriteAllBytes($notes, $bytes)
    $notesDigest = (Get-FileHash $notes).Hash.ToLowerInvariant()
    Assert-Blocked 'GetString|UTF-8 Markdown' 0
}
Write-Host 'Draft release checks passed.'
