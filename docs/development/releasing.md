# Flee.Next release checklist

## Commit checks

Run `./tools/Initialize-Dev.ps1` once per clone (Git 2.54+, PowerShell 7+, `tar`,
Windows or Linux x64). The local `commit-msg` hook checks messages offline.
Use Conventional Commits such as `fix(parser): handle decimal commas`. Merges are excluded.

After a version change, run `./tools/Restore-Tools.ps1`. CI uses the same restore.
To upgrade Convco, update the version and both archive and executable SHA-256
hashes for each platform in [versions.json](../../tools/versions.json).

## Choose the version

- Check the [API baseline](../../src/Flee/PackageValidation.targets). Start with `Flee 2.0.0`.
  After each stable release, pin `Flee.Next` to that version on its release line. Never pin a preview or RC.
- **Patch** fixes bugs without changing the public API. Document corrected calculation results.
  **Minor** allows compatible additions. **Major** requires review and migration notes for each break,
  including incompatible changes to expression syntax or evaluation.
- Start preview and RC numbering at 1 for each target, e.g. `2.0.1-preview.1` → `2.0.1-rc.1` → `2.0.1`.
  Use immutable `v<version>` tags. Never reuse a published version or publish `0.0.0-local`.

## Verify the candidate

Use a clean checkout, Git, PowerShell 7+, .NET 10 and 11 SDKs, ICU on Linux and
the .NET Framework 4.8 Developer Pack and runtime on Windows.
Keep disposable local output under `.scratch/` and exclude it in `.git/info/exclude`.

```powershell
$version = '2.0.1-preview.1'
$out = Join-Path .scratch ([guid]::NewGuid().ToString())
./test/Test-Commits.ps1 -Base origin/master
./test/Build-Package.ps1 -Version $version -Output $out
$hosts = @('net10.0', 'net11.0')
if ($IsWindows) { $hosts += 'net48' }
foreach ($framework in $hosts) {
    ./test/Test-Runtime.ps1 -Framework $framework -Version $version -Output $out
}
```

Before merging, require [CI](../../.github/workflows/ci.yml) to pass the commit check,
package validation and all five runtime jobs.

CI packs once. Windows and Linux test Debug and Release, then run a consumer
against the same package. Expect `netstandard2.0` on .NET Framework 4.8 and
`net10.0` on both modern runtimes. Inspect the uploaded TRX files and logs on failure.
Release workflows call CI with the candidate version and reuse its `candidate` artifact.

- Check the `API baseline` line in the pack log. Discard artifacts if any check fails.
- For `CP0002`, a member only on `[Baseline]` was removed or renamed. A candidate-only member
  is an addition. `CP0017` flags a renamed parameter. Restore missing framework assets.
- Suppress only reviewed major-version breaks in `src/Flee/CompatibilitySuppressions.xml`.
  Specify the diagnostic, member and assemblies. Link the rationale and migration notes.
  Include the file in packaged sources and remove obsolete entries when updating the baseline.
- Before first publication, confirm NuGet.org access to the `Flee.Next` ID.
  Keep the matching `source.zip` with the release.
