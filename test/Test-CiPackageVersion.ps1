#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$select = "$PSScriptRoot/../tools/Get-CiPackageVersion.ps1"

function Assert-Version($Target, $Baseline, $Expected) {
    $actual = & $select -Target $Target -Baseline $Baseline
    if ($actual -cne $Expected) { throw "Expected $Expected for $Target against $Baseline, got $actual." }
}

Assert-Version master 2.0.1 2.1.0-preview.1
Assert-Version release/2.0 2.0.1 2.0.2-preview.1
Assert-Version master 2.1.3 2.2.0-preview.1
Assert-Version release/2.1 2.1.3 2.1.4-preview.1

# Exercise the real pin and the SDK properties used by dotnet pack.
foreach ($target in 'master', 'release/2.0') {
    $version = & $select -Target $target
    $result = dotnet msbuild "$PSScriptRoot/../src/Flee/Flee.csproj" "-p:Version=$version" `
        -getProperty:EnablePackageValidation,EnableStrictModeForBaselineValidation
    if ($LASTEXITCODE) { throw "MSBuild evaluation failed for $version." }
    $properties = ($result | ConvertFrom-Json).Properties
    if ($properties.EnablePackageValidation -ne 'true' -or
        ($properties.EnableStrictModeForBaselineValidation -eq 'true') -ne ($target -ne 'master')) {
        throw "Unexpected API validation mode for $target at $version."
    }
}
