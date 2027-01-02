#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../tools/ReleaseNotes.ps1"
$targets = [xml](Get-Content -Raw "$PSScriptRoot/../src/Flee/PackageValidation.targets")
$previous = $targets.Project.PropertyGroup.PackageValidationBaselineVersion

# Exercise the real pin and the SDK properties used by dotnet pack.
foreach ($bump in 'patch', 'minor', 'major') {
    $version = "$(Get-StableVersion $previous $bump)-preview.1"
    $result = dotnet msbuild "$PSScriptRoot/../src/Flee/Flee.csproj" "-p:Version=$version" `
        -getProperty:EnablePackageValidation,EnableStrictModeForBaselineValidation
    if ($LASTEXITCODE) { throw "MSBuild evaluation failed for $version." }
    $properties = ($result | ConvertFrom-Json).Properties
    if ($properties.EnablePackageValidation -ne 'true' -or
        ($properties.EnableStrictModeForBaselineValidation -eq 'true') -ne ($bump -eq 'patch')) {
        throw "Unexpected API validation mode for $bump at $version."
    }
}
