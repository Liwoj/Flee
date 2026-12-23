# Flee.Next release checklist

## Commit checks

Run `./tools/Initialize-Dev.ps1` once per clone (Git 2.54+, PowerShell 7+, `tar`,
Windows or Linux x64). The local `commit-msg` hook checks messages offline.
Use Conventional Commits such as `fix(parser): handle decimal commas`. Merges are excluded.

After a Convco version change, run `./tools/Restore-Tools.ps1`. CI uses the same restore.
To upgrade a tool, update its version and both SHA-256 hashes per platform in
[versions.json](../../tools/versions.json).

## Propose a release

Use full history and up-to-date tags. Keep [issue references and release notes](../../AGENTS.md)
in the final commit message when squashing.

```powershell
./tools/Restore-Tools.ps1 -Tool git-cliff
$release = ./tools/Get-ReleaseProposal.ps1 -Channel preview
$release.Version
$release.Notes
```

- Defaults are `-Target HEAD -Channel stable -Bump auto`. The result includes
  `BaseRevision`, `BaseVersion`, `TargetRevision`, `Bump`, `Version` and Markdown `Notes`.
  With no releasable commits, the version is null. The command runs offline and creates no tags.
- `fix`, `perf` and `build(package)` propose patch, `feat` minor, any breaking change major.
  `-Bump patch|minor|major` may raise the minimum. `Release-note:` changes only the wording.
- Notes start after the highest stable tag reachable from the target, initially
  the upstream `flee` commit. `-Channel preview` and `-Channel rc` count existing tags
  separately for each proposed version. Keep any bump override through promotion.
- Run `./test/Test-ReleaseProposal.ps1` after changing version rules or [cliff.toml](../../cliff.toml).

## Choose the version

- Check the [API baseline](../../src/Flee/PackageValidation.targets). Start with `Flee 2.0.0`.
  After each stable release, pin `Flee.Next` to that version on its release line. Never pin a preview or RC.
- **Patch** fixes bugs without changing the public API. Document corrected calculation results.
  **Minor** allows compatible additions. **Major** requires review and migration notes for each break,
  including incompatible changes to expression syntax or evaluation.
- Start preview and RC numbering at 1 for each target, e.g. `2.0.1-preview.1` → `2.0.1-rc.1` → `2.0.1`.
  Use immutable `v<version>` tags. Never reuse a published version or publish `0.0.0-local`.

## Prepare a draft

Run **Actions → Prepare release → Run workflow** on `master`. Keep **Validate without
creating a draft** checked first. Review the proposed version, changes and validation
summary. The run pins the dispatch SHA and checks for conflicting tags and releases.

For a real draft, dispatch again with the same channel and bump, unchecking the box.
Each dispatch validates its own build. Check the commit again if `master` moved.
Only the draft job can write. Edit the draft text freely. Keep the target, version
and files unchanged. No tag or NuGet publication is part of preparation.

- Keep the successful run and its `release-record/candidate.json` for approval.
  It records the commit, draft ID, candidate artifact ID and SHA-256 of the package,
  symbols and source archive. A dry run has no draft ID.
- After failure or cancellation, inspect Releases before a fresh dispatch. An upload
  failure may leave a partial draft. Delete only the confirmed unpublished draft
  for that run, after saving any edited notes. Never reuse a published version,
  replace individual assets or delete a tag. If a tag exists, investigate before retrying.
- If the record expires before approval, replace the draft through a fresh run.
  Use `pwsh -NoProfile -File ./test/Test-ReleaseDraft.ps1` to test the draft API locally with doubles.

## Verify the candidate

Use a clean checkout, Git, PowerShell 7.4+, .NET 10 and 11 SDKs, ICU on Linux and
the .NET Framework 4.8 Developer Pack and runtime on Windows.
Keep disposable local output under `.scratch/` and exclude it in `.git/info/exclude`.

```powershell
$version = $release.Version
if (!$version) { throw 'No releasable changes.' }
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

CI packs once and checks each portable PDB against the DLL, Source Link revision and source hashes.
Windows and Linux test a Debug build and the packaged Release DLL, then run a consumer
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
