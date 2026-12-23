#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('stable', 'preview', 'rc')][string]$Channel = 'stable',
    [ValidateSet('auto', 'patch', 'minor', 'major')][string]$Bump = 'auto',
    [string]$Target = 'HEAD',
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Repository = (Resolve-Path -LiteralPath $Repository).Path
$Channel = $Channel.ToLowerInvariant()
$Bump = $Bump.ToLowerInvariant()

function Invoke-ReleaseGit {
    git -C $Repository @args
    if ($LASTEXITCODE) { throw "Git failed while resolving release history ($args)." }
}

if ((Invoke-ReleaseGit rev-parse --is-shallow-repository) -ne 'false') {
    throw 'Release proposals require full history and tags. Use fetch-depth: 0 in CI.'
}
$head = Invoke-ReleaseGit rev-parse --verify --end-of-options "$Target^{commit}"

# A preview or RC never cuts off the notes for the eventual stable release.
$stable = Invoke-ReleaseGit tag --merged $head --sort=-version:refname --list 'v*' |
    Where-Object { $_ -cmatch '^v(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}$' } |
    Select-Object -First 1
if ($stable) {
    $previous = [version]$stable.Substring(1)
    $base = Invoke-ReleaseGit rev-parse --verify "refs/tags/$stable^{commit}"
} else {
    $previous = [version]'2.0.0'
    $base = 'f3b4fe20653f8ab13657e136755c1885cf8fde7e'
    Invoke-ReleaseGit merge-base --is-ancestor $base $head
}

# Use the same filtered commits for version selection and Markdown rendering.
$cliff = & "$PSScriptRoot/Restore-Tools.ps1" -Tool git-cliff -CheckOnly
$options = @('--offline', '--no-exec', '--config', "$root/cliff.toml",
    '--repository', $Repository, '--ignore-tags', '.*')
$range = "$base..$head"
$json = & $cliff @options --context $range
if ($LASTEXITCODE) { throw "Cannot parse $range." }
$releases = @($json | ConvertFrom-Json)
if ($releases.Count -gt 1) { throw "Expected a single release for $range." }
$changes = $releases.commits

$minimum = if (!$changes) {
    'none'
} elseif ($changes.breaking -contains $true) {
    'major'
} elseif ($changes.group -contains 'Features') {
    'minor'
} else {
    'patch'
}

$proposal = [pscustomobject]@{
    BaseRevision = $base
    BaseVersion = $previous.ToString()
    TargetRevision = $head
    Bump = $minimum
    Version = $null
    Notes = ''
}
if ($minimum -eq 'none') {
    if ($Bump -ne 'auto') { throw 'No releasable changes in this range.' }
    return $proposal
}

$levels = 'patch', 'minor', 'major'
if ($Bump -eq 'auto') { $Bump = $minimum }
if ($levels.IndexOf($Bump) -lt $levels.IndexOf($minimum)) {
    throw "A $Bump bump is below the required $minimum bump."
}
$proposal.Bump = $Bump
$version = switch ($Bump) {
    'major' { "$($previous.Major + 1).0.0" }
    'minor' { "$($previous.Major).$($previous.Minor + 1).0" }
    'patch' { "$($previous.Major).$($previous.Minor).$($previous.Build + 1)" }
}

# Tags reserve versions repository-wide, even when created on another branch.
if ($Channel -ne 'stable') {
    $prefix = "v$version-$Channel."
    $last = 0L
    foreach ($tag in (Invoke-ReleaseGit tag --list "$prefix*")) {
        $number = $tag.Substring($prefix.Length)
        if ($number -cmatch '^[1-9][0-9]*$') { $last = [Math]::Max($last, [long]$number) }
    }
    $version = "$version-$Channel.$($last + 1)"
} elseif (Invoke-ReleaseGit tag --list "v$version") {
    throw "Tag v$version already exists outside the selected history."
}

$markdown = & $cliff @options --tag "v$version" $range
if ($LASTEXITCODE -or !$markdown) { throw "Cannot render release notes for $version." }
$proposal.Version = $version
$proposal.Notes = ($markdown -join "`n").Trim() + "`n"
$proposal
