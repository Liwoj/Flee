#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
$package = "$Output/package"
if (Test-Path $package) { throw "Use a fresh output directory. $package already exists." }
$null = New-Item $package -ItemType Directory

dotnet pack "$root/src/Flee/Flee.csproj" -c Release -p:GeneratePackageOnBuild=false "-p:Version=$Version" `
    -p:ContinuousIntegrationBuild=true -p:IncludeSymbols=true -p:SymbolPackageFormat=snupkg -o $package -v:normal *> "$Output/pack.log"
if ($LASTEXITCODE) {
    Get-Content "$Output/pack.log" -Tail 30
    throw 'Package build or API validation failed.'
}
Select-String -Path "$Output/pack.log" -Pattern 'API baseline:|APICompat ran' | ForEach-Object { $_.Line.Trim() }

git -C $root archive --format=zip --output="$package/source.zip" HEAD
if ($LASTEXITCODE) { throw 'Source archive creation failed.' }
$files = @(Get-ChildItem $package -Filter '*.nupkg' -File)
if ($files.Count -ne 1) { throw 'Expected one NuGet package.' }
& "$PSScriptRoot/Test-ReleaseArtifacts.ps1" -Package $files[0].FullName -SourceArchive "$package/source.zip" -ExpectedVersion $Version
