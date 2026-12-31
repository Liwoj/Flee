# Stable release notes

Write for users upgrading from the previous stable version on this line.
Preview and RC notes come from commits since the preceding eligible prerelease
or the previous stable release if this is the first preview or RC.
Maintainers can [edit the generated description in the GitHub draft](../development/releasing.md#prepare-a-draft).
Those edits apply only to that prerelease. Keep the stable summary in Git.

## In a change PR

Add a short English Markdown fragment under `docs/release-notes/next/` on the
target branch. If the change has a tracking issue, prefix the descriptive
filename with its number, for example `267-collectible-emission.md` for
[#267](https://github.com/Liwoj/Flee/issues/267). For changes without an
issue, use a name such as `reflected-value-type.md`.

Keep the issue number out of the fragment text. Describe the observable
result and any action users must take. A corrected result can fit in one sentence.

> `Math.PI.GetType()` now returns `System.Double`.

Edit an existing fragment when refining the same change. If a preview adds
an operator and a later preview fixes it for `Int64`, describe the finished
operator once. If it is withdrawn before stable, remove its fragment.
Internal work and fixes confined to a preview can leave the fragments unchanged.
No version field or extra commit footer is required.

Check fragments when reverting code. A separate fragment commit survives a
code revert. If the fragment was later edited, an exact reversal of the
original commit may require [manual review](../development/releasing.md#reverts).

## In a stable finalization PR

1. Pin the intended package source SHA. Run the [release proposal](../development/releasing.md#propose-a-release)
   with `-Channel stable -Target <source-sha>` and the planned bump. Check the
   version and compare the branch's fragments with the cumulative commit notes,
   relevant issues and migration guidance.
2. Consolidate the net changes into `docs/release-notes/X.Y.Z.md` on the release
   line. Use nonempty UTF-8 Markdown without a BOM or NUL characters.
   Group related entries, explain compatibility effects and include
   concrete migration steps where needed. Remove only the fragments consumed
   by this release. Review the final document and deletions together.
3. If there was an RC, compare the last RC tag's commit with the package
   source SHA. Confirm identical source or list the changes since that RC.
   A later editorial commit belongs to the notes history. Record both revisions
   for review, inspect the intervening diff and verify the draft against
   the committed document. Correct stable notes through a PR.
4. When synchronizing back to `master`, keep fragments added for later releases.
   Resolve edit/delete conflicts by checking what shipped and retaining any
   remaining user-visible change in `next/`.

For the first stable release, prepare `2.0.1.md` directly from
[#131](https://github.com/Liwoj/Flee/issues/131) and the full proposal since
Flee 2.0.0. Check fixes after RC.1 as part of
[#239](https://github.com/Liwoj/Flee/issues/239). Skip historical fragments.
