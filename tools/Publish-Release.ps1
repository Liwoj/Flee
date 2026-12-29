#Requires -Version 7.4
param(
    [Parameter(Mandatory)][ValidateSet('Check', 'Plan', 'Upload', 'Finish')][string]$Stage,
    [Parameter(Mandatory)][string]$Directory
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/NuGetPublication.ps1"

# The manifest is a job output from this run, never an input or a release attachment.
$record = $env:RELEASE_MANIFEST | ConvertFrom-Json
$version = $record.version
$dry = $Stage -eq 'Check'
$number = '(?:0|[1-9][0-9]*)'
if ($env:GITHUB_REPOSITORY -cne 'Liwoj/Flee' -or $env:GITHUB_REF -cne 'refs/heads/master' -or
    $env:GITHUB_EVENT_NAME -cne 'workflow_dispatch' -or $env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}\z' -or
    $record.workflowRevision -isnot [string] -or $record.workflowRevision -cne $env:GITHUB_SHA -or
    $record.runId -isnot [string] -or $record.runId -cnotmatch '^[1-9][0-9]*\z' -or $record.runId -cne $env:GITHUB_RUN_ID -or
    $record.commit -isnot [string] -or $record.commit -cnotmatch '^[a-f0-9]{40}\z' -or
    $record.sourceBranch -isnot [string] -or $record.sourceBranch -cnotmatch '^(master|release/[0-9]+\.[0-9]+)\z' -or
    $record.notesRevision -isnot [string] -or $record.notesRevision -cnotmatch '^[a-f0-9]{40}\z' -or
    $record.notesSha256 -isnot [string] -or $record.notesSha256 -cnotmatch '^[a-f0-9]{64}\z' -or
    $record.candidateId -isnot [string] -or $record.candidateId -notmatch '^[1-9][0-9]*\z' -or
    $record.draftId -isnot [string] -or $record.dryRun -isnot [bool] -or $record.dryRun -ne $dry -or
    $version -isnot [string] -or $version -cnotmatch "^$number\.$number\.$number(?:-(?:preview|rc)\.[1-9][0-9]*)?\z") {
    throw 'Invalid release manifest or dispatch context.'
}
$hashes = & "$PSScriptRoot/Get-CandidateHashes.ps1" -Directory $Directory -Version $version
if ($record.sha256 -isnot [pscustomobject] -or (Compare-Object $hashes.Keys $record.sha256.PSObject.Properties.Name -CaseSensitive)) {
    throw 'Unexpected candidate hash keys.'
}
foreach ($name in $hashes.Keys) {
    if ($record.sha256.$name -isnot [string] -or $record.sha256.$name -cne $hashes[$name]) {
        throw "Candidate hash mismatch for $name."
    }
}
$package = Join-Path $Directory "FleeNext.$version.nupkg"
$symbols = Join-Path $Directory "FleeNext.$version.snupkg"
$tag = "v$version"
$api = 'https://api.github.com/repos/Liwoj/Flee'
$headers = @{ Authorization = "Bearer $env:GH_TOKEN"; Accept = 'application/vnd.github+json' }

function Get-ReleaseTag {
    $refs = Invoke-RestMethod "$api/git/matching-refs/tags/$tag" -Headers $headers
    $ref = $refs | Where-Object ref -CEQ "refs/tags/$tag"
    if ($ref -and ($ref.object.type -cne 'commit' -or $ref.object.sha -cne $record.commit)) {
        throw "Conflicting tag $tag."
    }
    return $ref
}

function Assert-ReleaseMetadata($Release, [bool]$Draft) {
    if ($Release.draft -isnot [bool] -or $Release.draft -ne $Draft -or $Release.id -ne $record.draftId -or
        $Release.tag_name -cne $tag -or $Release.target_commitish -cne $record.commit -or
        $Release.name -cne "FleeNext $version" -or $Release.prerelease -isnot [bool] -or
        $Release.prerelease -ne $version.Contains('-')) {
        throw 'Draft ID, version, commit, title or publication state changed.'
    }
    if ($Release.body -isnot [string] -or [string]::IsNullOrWhiteSpace($Release.body)) {
        throw 'Missing release notes.'
    }
    # For previews and RCs the recorded digest identifies only the generated text.
    if ($version.Contains('-')) { return }
    $bytes = [Text.Encoding]::UTF8.GetBytes($Release.body)
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
    if ($hash -cne $record.notesSha256) { throw 'Release notes changed.' }
}

function Assert-ApprovedDraft {
    $draft = Invoke-RestMethod $releaseUrl -Headers $headers
    Assert-ReleaseMetadata $draft $true
    if ($draft.assets.Count -ne $hashes.Count) { throw 'Draft asset count changed.' }
    foreach ($name in $hashes.Keys) {
        $asset = $draft.assets | Where-Object name -CEQ $name
        if (@($asset).Count -ne 1 -or $asset.state -cne 'uploaded' -or $asset.digest -cne "sha256:$($hashes[$name])") {
            throw "Draft asset mismatch for $name."
        }
    }
}

if ($dry) {
    if ($record.draftId -or (Get-ReleaseTag) -or (Get-NuGetUploadState $version $package $symbols) -ne 'Missing') {
        throw "Dry run expected a new version without a draft, tag or package."
    }
    Write-Host "Verified candidate files and availability of version $version. No publication requested."
    return
}

if ($record.draftId -notmatch '^[1-9][0-9]*\z') { throw 'Expected an approved draft ID.' }
$releaseUrl = "$api/releases/$($record.draftId)"
$reviews = Invoke-RestMethod "$api/actions/runs/$env:GITHUB_RUN_ID/approvals" -Headers $headers
$approved = $reviews | Where-Object {
    $_.state -ceq 'approved' -and $_.user.login -eq 'Liwoj' -and $_.environments.name -ccontains 'nuget'
}
if (!$approved) { throw 'Liwoj must approve the nuget deployment.' }

Assert-ApprovedDraft
$existing = Get-ReleaseTag
if ($Stage -eq 'Finish') {
    if (!$existing) { throw "Missing $tag." }
    if ($env:UPLOAD_RESULT -cne 'success' -and
        !($env:UPLOAD_PLAN -ceq 'Uploaded' -and $env:UPLOAD_RESULT -ceq 'skipped' -and [int]$env:GITHUB_RUN_ATTEMPT -gt 1)) {
        throw 'No confirmed NuGet upload.'
    }
    # Publish the verified draft without replacing its current description.
    $patch = @{ draft = $false; prerelease = $version.Contains('-') } | ConvertTo-Json
    $published = Invoke-RestMethod $releaseUrl -Headers $headers -Method Patch -ContentType 'application/json' -Body $patch
    Assert-ReleaseMetadata $published $false
    Write-Host "Published $tag on GitHub."
    return
}

# Resume only a failed attempt of this run. A matching tag alone proves no package identity.
if ($existing -and [int]$env:GITHUB_RUN_ATTEMPT -le 1) { throw "$tag existed before this run." }
$state = Get-NuGetUploadState $version $package $symbols
if (!$existing -and $state -ne 'Missing') { throw 'NuGet version exists without the reviewed tag.' }
if ($existing -and $state -ne 'Uploaded') {
    # Never infer permission to resend from a public 404. Bind consent to this attempt.
    $kind = if ($state -eq 'Missing') { 'package' } else { 'symbols' }
    $confirmation = "retry-$kind $version $env:GITHUB_RUN_ATTEMPT"
    if ($confirmation -cnotin @($approved.comment)) {
        throw "NuGet upload uncertain ($state). Check Manage Packages before explicitly approving a retry."
    }
}
if ($Stage -eq 'Plan') {
    if ($state -ne 'Uploaded' -and [string]::IsNullOrWhiteSpace($env:NUGET_USER)) {
        throw 'Set the NUGET_USER variable on the nuget environment.'
    }
    return $state
}

if (!$env:NUGET_API_KEY -or $state -cne $env:UPLOAD_PLAN -or $state -notin 'Missing', 'PackageOnly') {
    throw 'Missing credential or changed upload plan.'
}
if (!$existing) {
    $ref = @{ ref = "refs/tags/$tag"; sha = $record.commit } | ConvertTo-Json
    $null = Invoke-RestMethod "$api/git/refs" -Headers $headers -Method Post -ContentType 'application/json' -Body $ref
    if (!(Get-ReleaseTag)) { throw "Could not verify $tag." }
}

# An unsupported symbols endpoint can cause a successful exit without any PUT.
function Send-NuGetFile($File, [switch]$NoSymbols) {
    $options = @(if ($NoSymbols) { '--no-symbols' })
    $log = dotnet nuget push $File @options --force-english-output --source https://api.nuget.org/v3/index.json
    $log | Write-Host
    if ($LASTEXITCODE -or $log -cnotcontains 'Your package was pushed.') {
        throw "NuGet did not confirm upload of $File."
    }
}

if ($state -eq 'Missing') { Send-NuGetFile $package -NoSymbols }
Send-NuGetFile $symbols
