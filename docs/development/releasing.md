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

The preview compares pending changes on the base branch with the combined history
of both tips. A PR can remove a note, restore a previous change, bring in a stable
tag or lower the proposed version. The estimate assumes commit history is preserved.
It does not create tags or include uncommitted edits.

### Review the merge message

**Check PR title** runs when a PR opens, reopens, changes its title or receives
new commits. Edit the title to rerun the check without a dummy commit. Use a
Conventional Commit subject covering the highest impact in the PR, including
`!` for a breaking change. Keep migration details in `BREAKING CHANGE:` on the
relevant commit. Split unrelated changes into separate PRs.

Prefer squash for ordinary PRs. GitHub starts with the PR title and an empty
body. Review the intended message in the **Check PR title** summary.
It combines the title with commit metadata, including optional `Release-note:`
and issue references. Leave the PR description and checkboxes out of the message.
Use **Create a merge commit** to preserve separate changes. **Merge required:**
flags cases such as conflicting notes or migration details, reverts and
synchronization via [`sync/X.Y`](release-branches.md) into `master`. Synchronization still requires
a conventional title but skips the title impact comparison.

GitHub can require the PR check before merging. It cannot guarantee that the
final message matches the preview. For manual squash or auto-merge, verify the
subject and body before confirming. If the title, commits or target tip change,
refresh the preview and recheck any queued message. Use a real merge if the
integration method cannot preserve the reviewed metadata. **Merge required**
is advisory. Disable queued squash auto-merge when it appears. A single
`Release-note:` replaces the whole squash subject in incremental notes,
so check that it covers all relevant changes.

Record the reviewed base SHA, head SHA and title. With Convco and git-cliff
restored, reproduce the preview and audit the integrated commit after fetching it.
Use the original PR revisions even after the target branch advances.

```powershell
$pr = @{ Base = $baseSha; Head = $headSha; Title = $reviewedTitle }
# For a verified sync/X.Y into master, also set $pr.Synchronization = $true.
./tools/Get-MergeMessage.ps1 @pr
./tools/Get-MergeMessage.ps1 @pr -FinalCommit $integratedSha
```

The audit expects the reviewed base as first parent. A squash must match the
subject and body, allowing trailing `Co-authored-by:` lines and a ` (#N)`
subject suffix (which can add a PR link to the notes). A real merge must
have the reviewed head as second parent. Release generation uses the original
commits and ignores the merge message. Rebase merging is disabled.

Resolve discrepancies before release. Inspect the actual history and release
proposal, restore missing migration guidance or notes in a reviewed follow-up
PR and raise the minimum bump if needed. Recheck the proposal and rendered
notes without rewriting shared history.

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
  `BaseRevision`, `BaseVersion`, `TargetRevision`, `Bump`, `Version`, `NotesBaseRevision`,
  `NotesBaseTag` and Markdown `Notes`.
  With no releasable commits, the version is null. The command runs offline and creates no tags.
- `fix`, `perf` and `build(package)` propose patch, `feat` minor, any breaking change major.
  `-Bump patch|minor|major` may raise the minimum. `Release-note:` changes only the wording.
- The bump and cumulative stable notes use the highest reachable stable tag,
  initially upstream `flee`. Keep any bump override through promotion.
- Preview and RC notes start at the latest reachable prerelease of the same target
  version descended from the stable baseline, or at that baseline if none exists.
  Incomparable predecessors require review. At the same commit RC takes precedence,
  then the highest numeric suffix. Use the next RC after an RC on this line.
  A promotion can reuse the same source. Preview and RC numbers are reserved
  separately across all branches. An existing stable tag closes that version
  to further previews and RCs on every branch. Publication also checks for existing drafts.
- Run `./test/Test-ReleaseProposal.ps1` after changing version rules or [cliff.toml](../../cliff.toml).

### Reverts

Use a Conventional Commit subject such as `revert: withdraw modulo support`
and keep Git's separate `This reverts commit <full SHA>.` line. The proposal
checks ancestry and requires the exact inverse paths, modes and file contents.
It cancels pairs from newest to oldest. A second reversal restores the original
classification. An intervening edit to the same file can require review.

Withdrawing a preview feature can leave only a patch, even after a minor preview.
The next prerelease of the same target reports withdrawn user-visible changes.
If no releasable change remains since stable, there is no version to publish.

For a partial reversal or a change to stable behavior, review the actual API
and expression impact. Before merging, describe an independent corrective change
with its own conventional type and reference the original SHA in prose.
For an already committed exception, review a PR adding the full SHA to
`$reviewed` in [ReleaseNotes.ps1](../../tools/ReleaseNotes.ps1) and ensure the
commit is classified by git-cliff. Add a SHA-specific parser if necessary,
document the reason and test the resulting minimum bump and notes.

## Choose the version

- Check the [API baseline](../../src/Flee/PackageValidation.targets). Start with `Flee 2.0.0`.
  After each stable release, pin `FleeNext` to that version on its release line. Never pin a preview or RC.
- **Patch** fixes bugs without changing the public API. Document corrected calculation results.
  **Minor** allows compatible additions. **Major** requires review and migration notes for each break,
  including incompatible changes to expression syntax or evaluation.
- Start preview and RC numbering at 1 for each target, e.g. `2.0.1-preview.1` → `2.0.1-rc.1` → `2.0.1`.
  Use immutable `v<version>` tags. Never reuse a published version or publish `0.0.0-local`.

## Check the documentation for a stable release

- Before selecting the RC source, check the installation command, badge and
  guide links in the [package README](../../README.md). NuGet displays the
  README from the package source. Promoting an existing RC keeps that copy,
  even if the notes revision contains a newer README. Correcting a published
  [NuGet README](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org)
  requires a new package version.
- **Prepare release** requires both example jobs and both site builds for every
  stable candidate, including dry runs. Check these results in the release run.
  A successful PR site check can skip the builds when inputs are unchanged.
  Review the guide and migration notes for changed behavior.
  For the first release, complete the setup in [#152](https://github.com/Liwoj/Flee/issues/152).
- After publication, check **Publish documentation** for the selected version,
  revision, exact NuGet package tests and live site checks. Only the highest
  stable version updates the site. Preview and RC releases skip deployment.
- If Pages fails, resolve the reported problem and rerun **Publish documentation**
  on master. Keep the NuGet release and tag intact. For a guide correction,
  start from the recorded `notesRevision` and follow [the correction procedure](documentation-site.md#retry-or-correct-the-guide).
- Run the documentation tests with the [migration runners](documentation-site.md#migration-guides)
  pinned to Flee 2.0.0 and FleeNext 2.0.1.
  Verify the public site and licensing before linking it from the README.

## Finalize stable notes

Follow the [fragment and consolidation guide](../release-notes/README.md).
The proposal remains a cumulative audit. A stable dry run or draft requires
the reviewed `docs/release-notes/X.Y.Z.md` at the pinned revision. Missing or
invalid notes stop preparation. Preview and RC drafts use generated notes.

To inspect committed text locally, resolve both SHAs and run

```powershell
$source = git rev-parse HEAD
$release = ./tools/Get-ReleaseProposal.ps1 -Target $source -Channel stable
./tools/Get-StableReleaseNotes.ps1 -Version $release.Version -SourceRevision $source -NotesRevision $source
```

The workflow reads stable notes at the pinned branch tip. A later notes
revision may contain release fragments, the final document, guide Markdown,
process guidance and the specific CI paths in [ReleaseSource.ps1](../../tools/ReleaseSource.ps1).
Changes to package inputs, build scripts and unrecognized workflows stop
preparation. The exact bootstrap commit from #247 is allowed for the original
2.0.1 RC.2 source on `release/2.0` only. If a fix changes the package, select
the new source and test another candidate.

## Prepare a draft

Run **Actions → Prepare release → Run workflow** on `master`. Keep **Dry run** checked first.
Leave **Use workflow from** on `master` for every line. The selected workflow
revision owns the release scripts and the approval request.

| Input | Selection |
| --- | --- |
| `source_branch` | `master` by default, or a protected `release/X.Y` matching the proposed version |
| `source_revision` | `HEAD` by default, a reachable tag such as `v2.0.1-rc.2`, or a full lowercase commit SHA reachable from that branch |
| `channel`, `bump` | Choose preview, rc or stable and normally leave the minimum bump on auto |

For the first rehearsal use `release/2.0`, `0c492ea411b56fd330bf3ebcb2383f0ef942b93c`,
`rc`, `auto` and dry run. Verify the proposed version and the comparison with
`v2.0.1-rc.1`. A later branch-only fix can use `HEAD`. To promote an unchanged
RC, select its tag and use stable after finalizing the document on that branch.
For stable releases retain the original run ID and archive the release record
for [Pages retries and guide corrections](documentation-site.md#retry-or-correct-the-guide).

Master is pinned at dispatch. For another branch GitHub supplies its tip at
the first checkout during preparation. Use an explicit SHA to avoid selecting
a newer source while queued. Serialized runs never retarget an approved
candidate. A later fast-forward generates a warning. Lost ancestry, missing
branch protection or changed artifacts stop the run. Review bypass actors
separately during [branch setup](release-branches.md). The effective rules API
does not list them.

Read-only jobs build and test the selected commit. A separate runner checks
the archive against Git and validates the package, symbols and Source Link with
the trusted workflow scripts. Stable examples use the package source and the
site uses the notes revision. Review the proposed version and validation summary.

For a real draft, dispatch again with the same channel and bump, unchecking the box.
Use the full tested SHA and compare all revisions. Each dispatch validates its
own build. Keep the target, version, title, prerelease flag and files unchanged.
No tag or NuGet publication is part of preparation.

- **Preview and RC** — Edit the description directly in the GitHub release
  draft to fix typos or clarify wording. Save it as a draft. You can edit it
  even after approval while it remains a draft. Publication requires nonblank
  text and preserves your edits. No commit change or rebuild is needed.
- **Stable** — The description must match the reviewed Markdown file exactly.
  Correct the file through a PR and prepare a fresh candidate.
- Keep the successful run and its `release-record/candidate.json` for approval.
  It records the workflow SHA, source branch, source and notes SHAs, notes digest,
  run ID, draft ID, candidate artifact ID and SHA-256 of the package,
  symbols and source archive. For previews and RCs, `notesSha256` identifies
  the generated notes delivered to the draft, which can differ from the
  published description. A dry run has no draft ID.
- If preparation fails before approval, inspect Releases before a fresh dispatch. An upload
  failure may leave a partial draft. Delete only the confirmed unpublished draft
  for that run. Never reuse a published version,
  replace individual assets or delete a tag. If a tag exists, investigate before retrying.
- If the record expires before approval, cancel the run and replace the unpublished draft.
  Use `pwsh -NoProfile -File ./test/Test-ReleaseDraft.ps1` to test the draft API locally with doubles.

### Historical source without a direct reference

[Test-ReleaseContext.ps1](../../tools/Test-ReleaseContext.ps1) checks the source
at proposal time (including dry runs), draft creation, review and publication.
If the source adds or modifies files under `.github/workflows/` relative to the
live default branch, we require a live branch tip at the exact source SHA.
An RC tag can select the source, but GitHub [rejected the 2.0.1 draft](https://github.com/Liwoj/Flee/actions/runs/52727986172)
with only the RC tag present. Check the branch tip again if the branch
advances while approval is pending. The source must still be reachable
from the selected protected branch.

If the check reports a missing reference, verify the pinned source and its
workflow files before pushing. Confirm that `origin` points to `Liwoj/Flee`.
As a maintainer, create a temporary branch with a create-only lease and
record its full ref and SHA for cleanup.

```powershell
$sha = Read-Host 'Reviewed 40-character source SHA'
if ($sha -cnotmatch '^[a-f0-9]{40}\z') { throw 'Expected a full lowercase SHA.' }
$ref = "refs/heads/release-source-$([guid]::NewGuid())"
git push "--force-with-lease=${ref}:" origin "${sha}:$ref"
if ($LASTEXITCODE) { throw 'Could not create temporary branch.' }
```

Keep the original protected `source_branch` and use the exact SHA as
`source_revision`. The temporary branch only supplies the reference.
Never create or move a release tag manually.

- If preparation failed, check for a partial draft as described above before
  starting a fresh dispatch.
- If publication failed after approval, preserve the draft and artifacts and
  follow [publication recovery](#approve-and-recover) on the same run.

Keep the branch until you verify the published tag points to `$sha`, or until
the release is abandoned with no pending runs, draft, tag or upload. Delete
only the temporary branch you created. If the lease fails, inspect the remote
branch before proceeding.

```powershell
if ($ref -cnotmatch '^refs/heads/release-source-[0-9a-f-]{36}\z' -or
    $sha -cnotmatch '^[a-f0-9]{40}\z') { throw 'Check the recorded ref and SHA.' }
git push "--force-with-lease=${ref}:$sha" origin ":$ref"
```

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
For a real run, compare the draft with the pinned revisions and hashes in the Actions summary.
**Review deployments → nuget → Approve and deploy** authorizes public distribution,
including for previews. Reject or cancel to stop. Never use GitHub's manual Publish button.
After rejection, confirm that no tag or upload exists before removing the
unpublished draft and dispatching again. Do not rerun preparation within an
existing run. Only retry failed publication jobs against the original record.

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

## Close out a stable release

After **Verify release** succeeds, track the following in the release issue
([#131](https://github.com/Liwoj/Flee/issues/131) for 2.0.1). Link the verification
run, reviewed PRs, resulting SHAs and check results. Keep ordinary development
open. Finish this checklist before preparing the next release from master.

- [ ] Update the [API baseline](../../src/Flee/PackageValidation.targets) in a
  reviewed PR on the published line. For 2.0.1 change
  `PackageValidationBaselineName` from `Flee` to `FleeNext` and
  `PackageValidationBaselineVersion` from `2.0.0` to `2.0.1`. Use a literal
  verified stable version. Preserve strict patch validation and check the
  package job's `API baseline` line. The release tag still points to the
  source built against the previous baseline.
- [ ] For 2.0.1, change the [After runner](../../test/Flee.Migration/After/Flee.Migration.After.csproj)
  to use its existing `FleeNext` reference at `[2.0.1]` by default. Keep the
  Before runner on `Flee` at `[2.0.0]`. Run
  `dotnet test test/Flee.Documentation.Tests -c Release --filter FullyQualifiedName~MigrationMatchesDocumentedResults`
  without property overrides. Require both cases to pass and retain these
  pins when later API baselines advance.
- [ ] [Synchronize the stabilization line](release-branches.md#synchronize-and-retire)
  including the post-release changes. Skip the merge if the entire tip is
  already integrated or publication was from master. For a later maintenance
  patch follow the [backport procedure](release-branches.md#backport-a-fix).
- [ ] Fetch full history and tags. For the new highest stable release, check
  its tag and the next proposal from an updated master checkout. For example,
  after 2.0.1 run

  ```powershell
  git fetch origin --tags
  git merge-base --is-ancestor v2.0.1 origin/master
  if ($LASTEXITCODE) { throw 'Stable tag missing from master.' }
  $tip = git rev-parse origin/master
  ./tools/Test-ReleaseBaseline.ps1 -Branch master -Commit $tip
  $next = ./tools/Get-ReleaseProposal.ps1 -Target $tip
  $next.BaseVersion
  $next.Notes
  ```

  Expect `2.0.1` and only changes since the tag. A null proposed version is
  valid if there are no releasable changes. **Prepare release** checks the
  selected source's explicit baseline against stable history. Record the
  migration and synchronization evidence separately, even if the tag was
  reachable before synchronization.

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

For PRs targeting `master` and pushes to it, [CI version selection](../../tools/Get-CiPackageVersion.ps1)
uses the same Conventional Commits and revert rules as the automatic release
proposal. It examines the checked-out PR merge or pushed tip since the latest
reachable stable tag. From `2.0.1`, fixes select `2.0.2`, features `2.1.0` and
breaking changes `3.0.0`. Internal-only changes use the next patch for validation.
Other targets always use the next patch of their pinned API baseline.

CI appends `-preview.1` for testing only. To reproduce the selection on the
same revision with full history and tags, restore git-cliff and run
`$version = ./tools/Get-CiPackageVersion.ps1 -Target master` before packing.
Prepare release supplies its exact candidate version and reuses the tested artifact.

- Check the `API baseline` line in the pack log. Discard artifacts if any check fails.
- For `CP0002`, a member only on `[Baseline]` was removed or renamed. A candidate-only member
  is an addition. `CP0017` flags a renamed parameter. Restore missing framework assets.
- Suppress only reviewed major-version breaks in `src/Flee/CompatibilitySuppressions.xml`.
  Specify the diagnostic, member and assemblies. Link the rationale and migration notes.
  Include the file in packaged sources and remove obsolete entries when updating the baseline.
- Before first publication, confirm NuGet.org access to the `FleeNext` ID.
  Keep the matching `source.zip` with the release.
