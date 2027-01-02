#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Target,
    [version]$Baseline = ([xml](Get-Content -Raw "$PSScriptRoot/../src/Flee/PackageValidation.targets")).Project.PropertyGroup.PackageValidationBaselineVersion
)

# Only master opts into additive API changes. Other targets keep patch validation.
if ($Target -ceq 'master') {
    "$($Baseline.Major).$($Baseline.Minor + 1).0-preview.1"
} else {
    "$($Baseline.Major).$($Baseline.Minor).$($Baseline.Build + 1)-preview.1"
}
