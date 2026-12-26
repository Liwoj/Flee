#Requires -Version 7.4
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(-(preview|rc)\.\d+)?$')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$Hash,
    [Parameter(Mandatory)][string]$Packages
)

$ErrorActionPreference = 'Stop'
$project = "$PSScriptRoot/Flee.Documentation.Tests"
$packages = (New-Item -ItemType Directory -Path $Packages).FullName
$settings = @("-p:FleeDocumentationVersion=$Version", "-p:RestorePackagesPath=$packages")
dotnet restore $project @settings --source https://api.nuget.org/v3/index.json --no-http-cache
if ($LASTEXITCODE) { throw 'Documentation restore failed.' }

$package = "$packages/fleenext/$Version/fleenext.$Version.nupkg"
if ((Get-FileHash -LiteralPath $package).Hash -ne $Hash) {
    throw 'Documentation restore did not use the verified NuGet package.'
}
dotnet test $project @settings --no-restore -c Release
if ($LASTEXITCODE) { throw 'Published package examples failed.' }
