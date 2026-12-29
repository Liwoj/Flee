#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Notes,
    [Parameter(Mandatory)][string]$Hashes,
    [string]$NotesSha256
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_EVENT_NAME -ne 'workflow_dispatch' -or $env:GITHUB_REF -cne 'refs/heads/master' -or
    $env:GITHUB_REPOSITORY -cne 'Liwoj/Flee' -or $env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}$') {
    throw 'Draft creation requires a manual run on Liwoj/Flee master.'
}
$files = & "$PSScriptRoot/Get-CandidateHashes.ps1" -Directory $Directory -Version $Version
if (($files | ConvertTo-Json -Compress) -cne $Hashes) { throw 'Candidate changed after validation.' }
$stable = !$Version.Contains('-')
if ($stable) {
    . "$PSScriptRoot/StableNotesText.ps1"
    $document = Read-StableNotesText ([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Notes).Path))
    if ($document.Sha256 -cne $NotesSha256) { throw 'Stable release notes changed after selection.' }
    $body = $document.Notes
} else {
    $body = Get-Content -LiteralPath $Notes -Raw -Encoding utf8
}
if ([string]::IsNullOrWhiteSpace($body)) { throw 'Missing release notes.' }

$repo = $env:GITHUB_REPOSITORY
$headers = @{ Authorization = "Bearer $env:GH_TOKEN"; Accept = 'application/vnd.github+json' }
$api = "https://api.github.com/repos/$repo/releases"
$payload = @{
    tag_name = "v$Version"
    target_commitish = $env:GITHUB_SHA
    name = "FleeNext $Version"
    body = $body
    draft = $true
    prerelease = $Version.Contains('-')
}
& "$PSScriptRoot/Test-ReleaseVersion.ps1" -Version $Version
$draft = Invoke-RestMethod -Method Post -Uri $api -Headers $headers -ContentType 'application/json; charset=utf-8' `
    -Body ($payload | ConvertTo-Json -Compress)
if (!$draft.id -or !$draft.draft -or $draft.tag_name -cne $payload.tag_name -or
    $draft.target_commitish -cne $env:GITHUB_SHA -or
    ($stable -and ![string]::Equals($draft.body, $body, [StringComparison]::Ordinal))) { throw 'Unexpected draft response.' }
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
