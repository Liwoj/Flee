#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Target,
    [string]$Repository = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseNotes.ps1"

$bump = 'patch'
if ($Target -ceq 'master') {
    # Actions checks out the proposed merge for PRs and the pushed tip for pushes.
    if ((Invoke-BaselineGit $Repository rev-parse --is-shallow-repository) -ne 'false') {
        throw 'CI version selection requires full history and tags.'
    }
    $head = Invoke-BaselineGit $Repository rev-parse HEAD
    $baseline = Get-ReleaseBaseline $Repository $head
    $previous = $baseline.Version
    $changes = Get-ReleaseRange $Repository $baseline.Revision $head
    if ($changes.Bump -ne 'none') { $bump = $changes.Bump }
} else {
    # Keep maintenance validation on the pinned API line regardless of commit types.
    $targets = [xml](Get-Content -Raw "$Repository/src/Flee/PackageValidation.targets")
    $previous = $targets.Project.PropertyGroup.PackageValidationBaselineVersion
}

"$(Get-StableVersion $previous $bump)-preview.1"
