# Release branches

Develop on `master`. Open a protected `release/X.Y` only when a release needs
stabilization alongside new development or a supported version needs a backport.
Start topic branches at the latest tip of their target. Limit maintenance PRs
to compatible fixes, associated tests, documentation and necessary infrastructure.
Review the diff for compatibility and require explicit maintainer consent for
each release PR before integration, including auto-merge. The repository's
supply-chain approval rules still apply. Keep publication on master.

## Active policy

Both `master` and `release/*` require all 14 checks listed below, an up-to-date
branch and resolved conversations. The `site` check always reports a result
and may skip expensive builds when the inputs are unchanged. Keep squash and
merge commits enabled and rebase merging disabled. Use a real merge for
synchronization and whenever the preview requires one.

## Stage protection

These are maintainer operations requiring separate approval. Record the
repository merge settings, active rulesets (including bypass actors) and
effective branch rules before each change. Save the original JSON for rollback.
See [GitHub branch rules](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets).

1. Keep the master ruleset intact. Before creating a maintenance ref, protect
   `refs/heads/release/*` against deletion, force pushes and updates without a
   PR. Require resolved conversations and strict up-to-date checks. Allow no
   update bypass. Use a separate creation restriction with a maintainer-only
   exception. Exempt creation alone from status checks so the reviewed initial
   SHA can be installed. Keep retirement privileges separate from updates.
2. For the original 2.0 bootstrap, initially mirror the nine GitHub Actions checks on the historical
   line. Confirm the workflows at the reviewed source provide all nine on PRs.
   For older tags stage only checks present there. Do not require checks on
   creation or rely on a push run at an old revision.
3. Create the ref at the reviewed full SHA or peeled tag. Verify the SHA and
   effective rules. Test rejected direct updates, deletion and a failing PR on
   a disposable branch with equivalent rules before using the protected line.
   Pick an unused numeric name such as `release/999.999` so the push filters
   and PR target check also accept it. Verify a passing topic PR there too.
   Never probe by pushing to master or a live maintenance branch.
4. Bootstrap through a reviewed PR. Verify push CI and documentation after
   integration. Run a topic PR on **each** target and record the check URLs
   and results. Exercise title edits and both impact exemptions. Only then add
   the five new checks to each verified target. Keep master ruleset `30558568`
   separate throughout. Require checks from GitHub Actions (app ID `15368`).

| Stage | Required check names |
| --- | --- |
| Existing | `commits`, `package`, `csharp-style (ubuntu-latest)`, `csharp-style (windows-latest)` |
| Existing | `test (ubuntu-latest, net10.0)`, `test (ubuntu-latest, net11.0)`, `test (windows-latest, net10.0)`, `test (windows-latest, net11.0)`, `test (windows-latest, net48)` |
| Additional | `Check PR title`, `Check change impact`, `examples (ubuntu-latest)`, `examples (windows-latest)`, `site` |

### Initial merge policy rollout

After both targets pass, review queued auto-merges. Enable squash with the PR
title as default and an empty body. Allow merge and squash in repository
settings and both PR rulesets, then disable rebase. Keep merge commits enabled.
Prefer squash for ordinary work and supply the [reviewed message](releasing.md#review-the-merge-message).
The check cannot select a merge method. Use a real merge whenever it requests
one.

## Bootstrap 2.0

Create `release/2.0` at `0c492ea411b56fd330bf3ebcb2383f0ef942b93c`, the parent
of `0241eb1`. Record this immutable RC.2 source separately from the branch tip.
Use the reviewed master commit that introduced the [bootstrap list](release-2.0-bootstrap.txt).
Inspect the list and the diff before committing. Run from a clean clone root.

```powershell
git fetch origin --tags
$source = '0c492ea411b56fd330bf3ebcb2383f0ef942b93c'
if ((git rev-parse origin/release/2.0) -ne $source) { throw 'Review the changed branch tip.' }
if ($reviewedMasterSha -cnotmatch '^[a-f0-9]{40}$') { throw 'Pin the reviewed master SHA.' }
$reviewed = git rev-parse --verify "$reviewedMasterSha^{commit}"
if ($LASTEXITCODE) { throw 'Supply the reviewed master SHA.' }
git merge-base --is-ancestor $reviewed origin/master
if ($LASTEXITCODE) { throw 'Expected a reviewed revision on master.' }
git switch -c ci/bootstrap-2.0 origin/release/2.0
if ($LASTEXITCODE) { throw 'Cannot start bootstrap.' }
git show "${reviewed}:docs/development/release-2.0-bootstrap.txt" |
    git --literal-pathspecs restore --source=$reviewed --staged --worktree --pathspec-from-file=-
if ($LASTEXITCODE) { throw 'Cannot restore the reviewed paths.' }
git diff --cached --stat
git diff --cached --exit-code -- src test/Flee.Test
if ($LASTEXITCODE) { throw 'Unexpected library or test changes.' }
```

Commit as `ci: bootstrap release branch infrastructure` with the reviewed SHA
in the body. Submit only the listed files to `release/2.0`. Include the release workflow and
its test fixtures together because the site tests inspect the stable gate.
Do not merge master into this branch. Recheck the proposal against the pinned
source and `v2.0.1-rc.1` before the rehearsal in #239.

## Synchronize and retire

After verifying stable publication and merging the
[post-release PRs](releasing.md#close-out-a-stable-release), fetch both tips
and tags. Check the release tip even when master already contains the tag.
A branch-only RC fix, final notes or a baseline update may still be missing.
If the tip is already an ancestor of master, record that result and skip
the redundant merge. Otherwise start `sync/X.Y` in this repository
from `origin/master` and run `git merge --no-ff origin/release/X.Y`. Resolve
conflicts on the temporary branch. Open its PR into master. **Check PR title**
checks that the head has exactly those two parents in that order. Rebuild the
merge if either tip moves. Check both tips again before merging. Assess the
net diff under the same change impact rules as any PR. For changes under
`src/Flee/` assess both exemptions. Use **Create a merge commit** manually.
Fetch and verify `git merge-base --is-ancestor <release-tip> origin/master`. Auto-deletion
can now remove the temporary head safely. Never use a protected branch as
the PR head.

Resolve conflicts **in the merge commit**. Preserve master-only development
and newer API baselines. Keep the reviewed stable document intact and remove
only the fragment content it consumed. If master also edited a consumed
fragment, retain the remaining change under `docs/release-notes/next/` relative
to the new stable document. Review clean merges for the same issues. Verify
the resulting tree and release preview before integration.

Retire only after synchronization, closure of dependent PRs and confirmation
that a verified release tag is available. Record the final SHA. Authorize
deletion for that exact branch only, retain protection against updates, then
restore the deletion rule. To resume maintenance, repeat staging from the
latest verified stable tag of that line and backport individually.

## Backport a fix

Support the latest stable by default. Agree on older fixes individually.
Fix master first when affected. Start a separate topic from the protected
maintenance tip and use `git cherry-pick -x <fix-sha>` or adapt the fix and
cite the original commit. Include a regression test and assess the stable
fragment and documentation against that line. Check both lines independently,
including package validation and the release proposal. Open a draft PR for
the maintenance line and obtain specific maintainer consent before integration.

For example, after 2.1.0, verify that `release/2.0` includes the post-2.0.1
baseline update. If recreated from `v2.0.1`, restore that update through a
reviewed PR first. Expect a compatible fix to propose 2.0.2 against FleeNext
2.0.1. After verification pin 2.0.2 on that line only. Keep the 2.1.0
baseline and guide current. Carry any missing fixes forward individually.
Avoid routine whole-branch merges for older maintenance releases.

## Roll back protection changes

For rollback, pause integrations and queued auto-merges. Re-enable the previous
methods before restoring saved rulesets and repository settings. Remove only
newly introduced check requirements that cannot run. Keep PR, force-push and
deletion protections active. Verify effective rules and rerun a topic PR.
Record the observed settings, checked SHAs and test outcomes in #231.
