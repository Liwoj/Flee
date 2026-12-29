#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Notes,
    [Parameter(Mandatory)][string]$Hashes,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}\z', Options = 'None')][string]$SourceRevision,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{64}\z', Options = 'None')][string]$NotesSha256
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_EVENT_NAME -cne 'workflow_dispatch' -or $env:GITHUB_REF -cne 'refs/heads/master' -or
    $env:GITHUB_REPOSITORY -cne 'Liwoj/Flee' -or $env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}\z') {
    throw 'Draft creation requires a manual run on Liwoj/Flee master.'
}
$files = & "$PSScriptRoot/Get-CandidateHashes.ps1" -Directory $Directory -Version $Version
if (($files | ConvertTo-Json -Compress) -cne $Hashes) { throw 'Candidate changed after validation.' }
. "$PSScriptRoot/StableNotesText.ps1"
$document = Read-StableNotesText ([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Notes).Path))
if ($document.Sha256 -cne $NotesSha256) { throw 'Release notes changed after selection.' }
$body = $document.Notes

$repo = $env:GITHUB_REPOSITORY
$headers = @{ Authorization = "Bearer $env:GH_TOKEN"; Accept = 'application/vnd.github+json' }
$api = "https://api.github.com/repos/$repo/releases"
$payload = @{
    tag_name = "v$Version"
    target_commitish = $SourceRevision
    name = "FleeNext $Version"
    body = $body
    draft = $true
    prerelease = $Version.Contains('-')
}
& "$PSScriptRoot/Test-ReleaseVersion.ps1" -Version $Version
$draft = Invoke-RestMethod -Method Post -Uri $api -Headers $headers -ContentType 'application/json; charset=utf-8' `
    -Body ($payload | ConvertTo-Json -Compress)
if ($draft.id -notmatch '^[1-9][0-9]*\z' -or $draft.draft -isnot [bool] -or !$draft.draft -or
    $draft.tag_name -cne $payload.tag_name -or $draft.name -cne $payload.name -or
    $draft.prerelease -isnot [bool] -or $draft.prerelease -ne $payload.prerelease -or
    $draft.target_commitish -cne $SourceRevision -or
    ![string]::Equals($draft.body, $body, [StringComparison]::Ordinal)) { throw 'Unexpected draft response.' }
Write-Host "Created draft $($draft.id) for $Version."

# Upload only to the ID just created. Never replace or delete an existing asset.
foreach ($name in $files.Keys) {
    $uri = "https://uploads.github.com/repos/$repo/releases/$($draft.id)/assets?name=$name"
    $asset = Invoke-RestMethod -Method Post -Uri $uri -Headers $headers -ContentType 'application/octet-stream' `
        -InFile (Join-Path $Directory $name)
    if ($asset.name -cne $name -or $asset.state -ne 'uploaded' -or $asset.digest -cne "sha256:$($files[$name])") {
        throw "Failed to verify uploaded asset $name on draft $($draft.id)."
    }
}
$draft.id
