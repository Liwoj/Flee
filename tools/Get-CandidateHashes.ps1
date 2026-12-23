#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Version
)

$ErrorActionPreference = 'Stop'
$files = @(Get-ChildItem -LiteralPath $Directory -Force)
$names = "Flee.Next.$Version.nupkg", "Flee.Next.$Version.snupkg", 'source.zip'
if (Compare-Object $names $files.Name -CaseSensitive) { throw 'Unexpected release candidate files.' }
$hashes = [ordered]@{}
foreach ($name in $names) {
    $file = Get-Item -LiteralPath (Join-Path $Directory $name)
    if (!$file.Length -or $file.LinkType) { throw "Invalid release file $name." }
    $hashes[$name] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}
$hashes
