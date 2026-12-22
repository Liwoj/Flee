# Releasing Flee.Next

## Choosing a version

Use [Semantic Versioning](https://semver.org/) and compare changes with the
last stable release. For the first release, use
[Flee 2.0.0](https://www.nuget.org/packages/Flee/2.0.0) as the baseline.

- **Patch** for backward-compatible fixes. If a fix changes an incorrect
  result, describe the affected expressions and the corrected result in
  the release notes.
- **Minor** for backward-compatible features.
- **Major** for breaking changes, including changes to supported expression
  syntax or evaluation semantics, even if the public .NET signatures stay
  the same.

If the changes remain patch-compatible, the first preview is
`2.0.1-preview.1` and the stable release is `2.0.1`. Number previews and
release candidates separately, starting at 1 for each target version
(`2.0.1-preview.2`, `2.0.1-rc.1`, `2.0.1-rc.2`). Drop the suffix for the
stable release. Prefix the exact package version with `v` for the Git tag,
for example `v2.0.1-rc.1` or `v2.0.1`. Never move a published tag or reuse
a published package version.

## Building and checking a release

Pass the version once as the MSBuild `Version` property. The package uses
that version. For `2.0.1-preview.1`, the DLL file version is `2.0.1.0` and
the informational version is `2.0.1-preview.1+<commit>`. Keep the assembly
name `Flee` and assembly version `1.0.0.0` for compatible releases.

Without an explicit version, builds use `0.0.0-local`, even in the Release
configuration. Never publish a local build. Before the first publication,
confirm that the publishing account can use the `Flee.Next` ID on NuGet.org.

Run these checks from the root of a clean checkout of the intended release
commit. Use PowerShell 7 or later with Git and .NET SDK 8 or later.

```powershell
$version = '2.0.1-preview.1'
$out = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
dotnet pack src/Flee/Flee.csproj -c Release -p:GeneratePackageOnBuild=false -p:Version=$version -o $out
if ($LASTEXITCODE) { throw 'Package build failed.' }

git archive --format=zip --output="$out/source.zip" HEAD
if ($LASTEXITCODE) { throw 'Source archive creation failed.' }

$package = @(Get-ChildItem $out -Filter '*.nupkg' -File)
if ($package.Count -ne 1) { throw 'Expected one NuGet package.' }
./test/Test-ReleaseArtifacts.ps1 -Package $package[0].FullName -SourceArchive "$out/source.zip" -ExpectedVersion $version
```

[The artifact check](../../test/Test-ReleaseArtifacts.ps1) verifies the package
ID, version and source commit in `Flee.Next.nuspec`, then checks the assembly
identity, file version and informational version for every target framework.
It compares the license files, notices, README and library sources in both
archives with the checkout.

Resolve any discrepancy before distributing the package. Keep the matching
source ZIP available with the binary release.

## Reviewing API compatibility

`dotnet pack` runs [SDK package validation](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator)
on the resulting NuGet package. Check the `API baseline` line in the build
log. A failed check can leave a package on disk. Discard it and fix the
failure before distributing anything.

[PackageValidation.targets](../../src/Flee/PackageValidation.targets) pins
the comparison package. NuGet restores it for validation only. The first
comparison is between `Flee` 2.0.0 and `Flee.Next`. Both ship `Flee.dll`.
After the first stable release, set `PackageValidationBaselineName` to
`Flee.Next` and `PackageValidationBaselineVersion` to the previous stable
version for the release line. Update the pin after each stable release.
Never use a preview or RC as the baseline.

- **Patch and local builds** use strict comparison. Adding or removing a
  public member fails validation. The target version determines the policy
  even for previews and RCs.
- **Minor releases** allow compatible additions. To check a new feature
  locally, use the intended minor version in the pack command above.
- **Major releases** still report breaking changes. Require explicit review
  of each break and include migration notes with the old usage and its
  replacement.

For each diagnostic, check the framework, member and direction of the
comparison. For example, `CP0002` for `ExpressionContext.CompileDynamic(string)`
present only on `[Baseline]` means the method was removed or renamed. A
member found only in the candidate is an addition. `CP0017` flags a renamed
parameter that can break callers using named arguments. Restore missing
frameworks even when NuGet can fall back to another compatible assembly.

For an approved major-version break, scope any entry in
`src/Flee/CompatibilitySuppressions.xml` to the diagnostic, member and
affected assemblies. Document the reason and link the migration notes.
Include the file in the packaged sources and remove obsolete entries when
advancing the baseline. Avoid blanket `NoWarn` settings and review
generated suppressions individually.

Run the behavior tests separately. An expression can return a different
result with identical public signatures.

```sh
dotnet test Flee.sln -c Release -p:GeneratePackageOnBuild=false
```
