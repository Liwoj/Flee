#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Cobertura,
    [Parameter(Mandatory)][string]$Output
)

$ErrorActionPreference = 'Stop'
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
if (Test-Path -LiteralPath $Output) { throw "Use a fresh output directory. $Output already exists." }
$xml = Get-Item -LiteralPath $Cobertura
if (!$xml.Length) { throw "Empty coverage file: $Cobertura" }

# Resolve the pinned local tool from the repository even when invoked from another directory.
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'ReportGenerator restore failed.' }
    dotnet tool run reportgenerator -- "-reports:$($xml.FullName)" "-targetdir:$Output" "-reporttypes:Html"
    if ($LASTEXITCODE -or !(Get-Item -LiteralPath "$Output/index.html").Length) {
        throw 'ReportGenerator did not produce an HTML report.'
    }
    Copy-Item -LiteralPath $xml.FullName -Destination "$Output/coverage.cobertura.xml"
}
finally {
    Pop-Location
}
