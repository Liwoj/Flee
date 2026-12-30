# C# changes

Follow [C# style](docs/development/csharp-style.md) and the repository
EditorConfig. Use .NET SDK 11 and PowerShell 7.4 or newer for formatting.
Run `./tools/Format-CSharp.ps1` before committing C# changes, review the
diff and keep unrelated edits out of the commit.
Use `-All -Check` for the CI check. Preserve expression literals, public
contracts and functional regions in documentation examples.

# Pull requests

Start a short-lived branch from the latest tip of the intended target in
`Liwoj/Flee` (this repository is a fork). Default to `origin/master`.
Use an active `release/X.Y` only for compatible fixes, associated tests,
documentation and necessary infrastructure. Never push directly to either
target. Summarize the change and verification in the PR.

- For release targets, open a draft and obtain explicit maintainer consent
  for the specific change before marking ready, enabling auto-merge or
  merging. Supply-chain approval requirements apply on both targets.
- On master, for routine low-risk fixes with no public API or compatibility changes,
  you may enable auto-merge after local verification. If all requirements
  already pass, you may merge directly through the PR.
- For larger changes, public API changes, breaking changes or uncertain scope,
  open a draft PR and leave auto-merge off. Wait for the maintainer's explicit
  decision before marking it ready or merging. If a routine fix grows beyond
  that scope, disable auto-merge and return the PR to draft before pushing.

Keep the branch up to date with its target, resolve review conversations and
let all required CI checks pass. Follow the [branch rollout](docs/development/release-branches.md).
Prefer squash with the reviewed message for ordinary PRs. Verify the body
before confirming, including for auto-merge. Use **Create a merge commit** when
preserving history, whenever the preview requires it and for all synchronization
PRs. Never merge master into a release branch.

After GitHub confirms the PR was merged, fetch with pruning and delete its
local topic branch only if the remote branch is gone and the local name and
tip match the PR's head branch and head SHA at merge time in this repository.
Never delete `master` or `release/*`. If still on the topic branch, switch
to the target only in a clean worktree you control. If the target is checked
out elsewhere, detach at `origin/<target>` instead. Leave other worktrees
untouched. Prefer `git branch -d`. If only its ancestry check fails, use
`-D` only after rechecking the safeguards above and confirming either a
squash or rebase merge or that the tip is an ancestor of `origin/<target>`.
If unsure, keep the branch and report why.

# Commits and release notes

Assess each PR against the previous stable release. When the user-visible
result changes, add, edit or remove a [stable release note](docs/release-notes/README.md)
under `docs/release-notes/next/` in the same PR. Keep preview-only fixes in
the incremental commit notes unless they change the stable summary.

For changes under `src/Flee/`, independently assess stable notes and user
documentation. Update affected guide pages, migration guidance and executable
examples in the same PR. Run `dotnet test test/Flee.Documentation.Tests -c Release`
against the branch. Review XML documentation manually for public API changes.
In the PR description, check only the [impact exemptions](.github/PULL_REQUEST_TEMPLATE.md)
for areas requiring no update. No extra explanation or commit footer is needed.

Use Conventional Commits. Choose `fix`, `perf`, `feat` or `build(package)` for changes
that affect consumers. Mark incompatible behavior or API changes with `!` and
explain the migration in a `BREAKING CHANGE:` footer.

- Add one optional `Release-note:` footer when the subject hides a user-visible
  effect, especially a corrected result, crash, compatibility change or required action.
  Write one sentence in English with a concrete example when useful. Omit it when
  the subject already works for users or the change is internal.
- Keep issue links separate. Use one `Fixes #N` per resolved issue and `Refs #N`
  for related work. Use full URLs for upstream issues. Keep these lines and
  the release note on the relevant commit. Merge commits are ignored.
- Separate the footer block from the subject or body with a blank line.

```text
fix: emit method calls for the reflected value type

Release-note: Math.PI.GetType() now returns System.Double.
Fixes #4
```

See the [release checklist](docs/development/releasing.md) for a local preview.

# Compatibility labels and milestones

Use exactly one label for the minimum release a change requires:

- `PATCH COMPATIBLE` for compatible fixes with no public API changes.
- `MINOR REQUIRED` for backward-compatible additions.
- `BREAKING CHANGE` for incompatible API or behavior changes (major only).

Classify issues by the expected impact of the planned change. When opening a
PR, assess the implementation independently of issue labels and commit types.
Use the highest minimum release required by any change in the PR, even when
it resolves multiple issues. Reassess the label if the scope changes.

Omit these labels for unassessed changes, documentation, release coordination
and internal work, including CI changes.

Set a milestone only for a planned stable release (e.g. `2.1.0`). Respect the
minimum above and any dependencies. Leave backlog issues without a milestone.
Keep target versions out of issue titles unless the issue tracks the release itself.
Use the same milestone for previews and RCs. Close it after the stable release.
