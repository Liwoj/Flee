# Flee.Next release checklist

## Choose the version

- Check the [API baseline](../../src/Flee/PackageValidation.targets). Start with `Flee 2.0.0`.
  After each stable release, pin `Flee.Next` to that version on its release line. Never pin a preview or RC.
- **Patch** fixes bugs without changing the public API. Document corrected calculation results.
  **Minor** allows compatible additions. **Major** requires review and migration notes for each break,
  including incompatible changes to expression syntax or evaluation.
- Start preview and RC numbering at 1 for each target, e.g. `2.0.1-preview.1` → `2.0.1-rc.1` → `2.0.1`.
  Use immutable `v<version>` tags. Never reuse a published version or publish `0.0.0-local`.

## Verify the candidate

Use a clean checkout, Git, PowerShell 7+ and the .NET 10 SDK. Run tests on
Windows (`net10.0` and `net48`, with the .NET Framework 4.8 Developer Pack and runtime)
and Linux (`net10.0`, with ICU). The project supplies the NUnit adapter for VSTest.
Expect a nonempty run per host and configuration. Pack once after both platforms pass.

```powershell
$version = '2.0.1-preview.1'
$out = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
foreach ($config in 'Debug', 'Release') {
    dotnet test Flee.sln -c $config -p:GeneratePackageOnBuild=false
    if ($LASTEXITCODE) { throw "$config tests failed" }
}
dotnet pack src/Flee/Flee.csproj -c Release -p:GeneratePackageOnBuild=false -p:Version=$version -o $out
if ($LASTEXITCODE) { throw 'Pack failed' }
git archive --format=zip --output="$out/source.zip" HEAD
if ($LASTEXITCODE) { throw 'Archive failed' }
$package = @(Get-ChildItem $out -Filter '*.nupkg' -File)
if ($package.Count -ne 1) { throw 'Expected one NuGet package' }
./test/Test-ReleaseArtifacts.ps1 -Package $package[0].FullName -SourceArchive "$out/source.zip" -ExpectedVersion $version
```

- Check the `API baseline` line in the pack log. Discard artifacts if any check fails.
- For `CP0002`, a member only on `[Baseline]` was removed or renamed. A candidate-only member
  is an addition. `CP0017` flags a renamed parameter. Restore missing framework assets.
- Suppress only reviewed major-version breaks in `src/Flee/CompatibilitySuppressions.xml`.
  Specify the diagnostic, member and assemblies. Link the rationale and migration notes.
  Include the file in packaged sources and remove obsolete entries when updating the baseline.
- Before first publication, confirm NuGet.org access to the `Flee.Next` ID.
  Keep the matching `source.zip` with the release.
