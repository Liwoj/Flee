# FleeNext release checklist

## Commit checks

Run `./tools/Initialize-Dev.ps1` once per clone (Git 2.54+, PowerShell 7+, `tar`,
Windows or Linux x64). The local `commit-msg` hook checks messages offline.
Use Conventional Commits such as `fix(parser): handle decimal commas`. Merges are excluded.

After a Convco version change, run `./tools/Restore-Tools.ps1`. CI uses the same restore.
To upgrade a tool, update its version and both SHA-256 hashes per platform in
[versions.json](../../tools/versions.json).

## Preview a pull request

Open the CI run summary for the PR or run the same preview locally with full history:

```powershell
git fetch origin master --tags
./tools/Restore-Tools.ps1 -Tool git-cliff
./tools/Get-PullRequestReleasePreview.ps1 -Base origin/master -Head HEAD
```

The preview shows only notes from commits introduced by the PR. It combines their
minimum bump with the base branch's pending changes to estimate the stable version
after merging. It does not create tags or include uncommitted edits.

## Propose a release

Use full history and up-to-date tags. The release proposal reads
[issue references and release notes](../../AGENTS.md) from individual commits
and ignores merge commits.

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
  After each stable release, pin `FleeNext` to that version on its release line. Never pin a preview or RC.
- **Patch** fixes bugs without changing the public API. Document corrected calculation results.
  **Minor** allows compatible additions. **Major** requires review and migration notes for each break,
  including incompatible changes to expression syntax or evaluation.
- Start preview and RC numbering at 1 for each target, e.g. `2.0.1-preview.1` → `2.0.1-rc.1` → `2.0.1`.
  Use immutable `v<version>` tags. Never reuse a published version or publish `0.0.0-local`.

## Check the documentation for a stable release

- Before tagging, confirm **Check documentation** passed for the release revision
  on Linux and Windows. Review the guide and migration notes for changed behavior.
  For the first release, complete the setup in [#152](https://github.com/Liwoj/Flee/issues/152).
- After publication, check **Publish documentation** for the selected version,
  revision, exact NuGet package tests and live site checks. Only the highest
  stable version updates the site. Preview and RC releases skip deployment.
- If Pages fails, resolve the reported problem and rerun **Publish documentation**
  on master. Keep the NuGet release and tag intact. For a guide correction,
  start from the published tag and follow [the correction procedure](documentation-site.md#retry-or-correct-the-guide).
- Once 2.0.1 is available, [pin the migration runner](documentation-site.md#migration-guides)
  to that package and run the documentation tests before developing the next release.
  Verify the public site and licensing before linking it from the README.

## Prepare a draft

Run **Actions → Prepare release → Run workflow** on `master`. Keep **Dry run** checked first.
Review the proposed version, changes and validation summary. The run pins the
dispatch SHA and checks for conflicting tags and releases.

For a real draft, dispatch again with the same channel and bump, unchecking the box.
Each dispatch validates its own build. Check the commit again if `master` moved.
Edit the draft text while the publication job waits for approval. Keep the target, version
and files unchanged. No tag or NuGet publication is part of preparation.

When editing notes through the GitHub API, send `tag_name`, `target_commitish`,
`draft: true` and the existing `prerelease` flag with the new `body`. A body-only
update can reset the planned tag to `untagged-…`. Read the draft back by ID and
verify the planned tag, commit and asset hashes against the run before approval.

- Keep the successful run and its `release-record/candidate.json` for approval.
  It records the commit, draft ID, candidate artifact ID and SHA-256 of the package,
  symbols and source archive. A dry run has no draft ID.
- If preparation fails before approval, inspect Releases before a fresh dispatch. An upload
  failure may leave a partial draft. Delete only the confirmed unpublished draft
  for that run, after saving any edited notes. Never reuse a published version,
  replace individual assets or delete a tag. If a tag exists, investigate before retrying.
- If the record expires before approval, cancel the run and replace the unpublished draft.
  Use `pwsh -NoProfile -File ./test/Test-ReleaseDraft.ps1` to test the draft API locally with doubles.

## Set up publishing once

1. [Register on NuGet.org](https://learn.microsoft.com/nuget/nuget-org/individual-accounts)
   with a Microsoft account and two-factor authentication. Choose a permanent public username.
   An individual account can own the package.
2. In [GitHub environments](https://github.com/Liwoj/Flee/settings/environments), configure
   `nuget` with Liwoj as required reviewer, self-review allowed, admin bypass disabled and
   only the branch `master` selected. Set its **environment variable** `NUGET_USER` to the
   exact NuGet profile name. The workflow needs no stored API key.
3. On NuGet.org, open your username → [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing).
   Select your account as package owner. Trust GitHub owner `Liwoj`, repository `Flee`,
   workflow file `release.yml` and environment `nuget`. Leave unlisting disabled. Limit the package pattern to
   `FleeNext`. Allow new packages and versions for the first upload. If the policy has
   a temporary activation window, check it before approving. After the first successful
   upload, restrict the policy to new versions of that package only.

## Approve and recover

A dry run checks the candidate without requesting NuGet credentials or creating a tag.
For a real run, review the draft, edited notes, commit and hashes in the Actions summary.
**Review deployments → nuget → Approve and deploy** authorizes public distribution,
including for previews. Reject or cancel to stop. Never use GitHub's manual Publish button.

The approved job checks the reviewed files, tags the commit and uploads the package
and symbols separately. After both uploads succeed it rechecks the draft and tag,
then publishes the GitHub release. NuGet validation and indexing can still be pending.

- On failure keep the tag, draft and artifacts. Check the upload logs and
  [Manage Packages](https://www.nuget.org/account/Packages). Never move a tag,
  replace a package or start a fresh build for the same version.
- If both files were accepted, wait for availability and **Re-run failed jobs** on
  the same run. Approve again without a comment. Matching downloads let the job
  finish the draft without uploading. If the release is already public, verify it.
- A 404 alone cannot confirm a failed upload. Only after confirming an upload never
  reached NuGet, approve the retry with the exact comment `retry-symbols <version> <attempt>`
  for missing symbols or `retry-package <version> <attempt>` for both files.
  Use the new run attempt number, for example `retry-symbols 2.0.1-preview.2 2`.
- Stop on conflicting contents, tag or draft. Investigate validation failures in
  Manage Packages and the owner's email. Use a new version for corrected packages.

## Verify a published release

Run **Actions → Verify release** on `master` with the exact version, e.g.
`2.0.1-preview.2`. This read-only check compares the public release assets,
signed NuGet contents, listing, symbols and Source Link, then runs five clean
NuGet.org consumers. Retry pending checks after indexing. Investigate mismatches
before promoting a release. Verification never uploads files.

## Verify the candidate

Use a clean checkout, Git, PowerShell 7.4+, .NET 10 and 11 SDKs, ICU on Linux and
the .NET Framework 4.8 Developer Pack and runtime on Windows.
Keep disposable local output under the Git-ignored `.scratch/` directory.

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
See [Code coverage](coverage.md) to inspect uncovered lines or reproduce the HTML report locally.
Release workflows call CI with the candidate version and reuse its `candidate` artifact.

- Check the `API baseline` line in the pack log. Discard artifacts if any check fails.
- For `CP0002`, a member only on `[Baseline]` was removed or renamed. A candidate-only member
  is an addition. `CP0017` flags a renamed parameter. Restore missing framework assets.
- Suppress only reviewed major-version breaks in `src/Flee/CompatibilitySuppressions.xml`.
  Specify the diagnostic, member and assemblies. Link the rationale and migration notes.
  Include the file in packaged sources and remove obsolete entries when updating the baseline.
- Before first publication, confirm NuGet.org access to the `FleeNext` ID.
  Keep the matching `source.zip` with the release.
