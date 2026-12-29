#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Branch,
    [Parameter(Mandatory)][string]$Commit,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseBaseline.ps1"

if ($Commit -cnotmatch '^[a-f0-9]{40}\z' -or $Branch -cnotmatch '^(master|release/[0-9]+\.[0-9]+)\z') {
    throw 'Expected a pinned commit and master or release/X.Y.'
}
if ((Invoke-BaselineGit $Repository rev-parse --is-shallow-repository) -ne 'false') {
    throw 'API baseline verification requires full history and tags.'
}

# A reachable-only lookup cannot detect a missing synchronization merge.
# A maintenance line must not inherit newer releases from other lines.
$pattern = if ($Branch -ceq 'master') { 'v*' } else { "v$($Branch.Substring(8)).*" }
$latest = Get-LatestStableTag -Repository $Repository -Pattern $pattern
$baseline = Get-ReleaseBaseline $Repository $Commit
if ($latest -and $latest -cne $baseline.Tag) {
    throw "Synchronize $latest into $Branch before releasing from $Commit."
}

# Inspect the selected source without evaluating its MSBuild code on master.
$path = 'src/Flee/PackageValidation.targets'
$xml = Invoke-BaselineGit $Repository show "${Commit}:$path"
$document = [xml]($xml -join "`n")
$expected = @{
    PackageValidationBaselineName = if ($baseline.Tag -ceq 'flee') { 'Flee' } else { 'FleeNext' }
    PackageValidationBaselineVersion = $baseline.Version.ToString()
}
foreach ($key in $expected.Keys) {
    $nodes = $document.SelectNodes("//$key")
    if ($nodes.Count -ne 1 -or !$document.SelectSingleNode("/Project/PropertyGroup[not(@Condition)]/$key") -or
        $nodes[0].HasAttributes -or $nodes[0].InnerText -cne $expected[$key]) {
        throw "Expected one unconditional $key set to $($expected[$key]) in $path at $Commit."
    }
}
Write-Host "Verified API baseline for $Branch at $Commit against $($baseline.Tag)."
