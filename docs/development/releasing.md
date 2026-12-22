# Checking release artifacts

Run these checks from the root of a clean checkout of the intended release
commit. Use PowerShell 7 or later with Git and the .NET SDK.

```powershell
$out = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
dotnet pack src/Flee/Flee.csproj -c Release -p:GeneratePackageOnBuild=false -o $out
if ($LASTEXITCODE) { throw 'Package build failed.' }

git archive --format=zip --output="$out/source.zip" HEAD
if ($LASTEXITCODE) { throw 'Source archive creation failed.' }

$package = @(Get-ChildItem $out -Filter '*.nupkg' -File)
if ($package.Count -ne 1) { throw 'Expected one NuGet package.' }
./test/Test-ReleaseArtifacts.ps1 -Package $package[0].FullName -SourceArchive "$out/source.zip"
```

[The artifact check](../../test/Test-ReleaseArtifacts.ps1) verifies the package
metadata, the source commit and the presence of a DLL for each target
framework. It compares the license files, notices, README and library
sources in both archives with the checkout.

Resolve any discrepancy before distributing the package. Keep the matching
source ZIP available with the binary release.
