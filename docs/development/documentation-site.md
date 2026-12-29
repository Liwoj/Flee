# Working on the documentation site

Run these commands from the repository root. Use the Node version in
[.node-version](../site/.node-version) and the pnpm version in
[package.json](../site/package.json).

```sh
pnpm --dir docs/site install --frozen-lockfile
pnpm --dir docs/site audit signatures
pnpm --dir docs/site build
pnpm --dir docs/site preview
```

Open the printed address under `/Flee/`. Use the built preview to check
Pagefind. Try searching for `UInt64` and following the result to Data types
and literals. For live editing run `pnpm --dir docs/site dev`.

## Update site dependencies

The [pnpm workspace policy](../site/pnpm-workspace.yaml) requires registry
releases to be at least 72 hours old. A missing publication date or a drop
in publisher trust fails installation. The policy also applies to the
committed lockfile. Transitive dependencies cannot introduce arbitrary Git
or tarball URLs. Dependency build scripts require explicit approval.

Update dependencies in `docs/site/` using the pinned pnpm version. Review
changes to the manifest, workspace settings and both documents in the lockfile.
Run the commands above before submitting an update. If a release is too new,
wait for it or choose an older compatible version. Investigate unexpected
publishers, source changes or build scripts before granting any exception.

The [shared CI build](../../.github/actions/build-docs/action.yml) verifies
registry signatures before running the site build. A signed package can
still contain a known vulnerability. Run `pnpm --dir docs/site audit` to
check advisories and `pnpm --dir docs/site why <package>` to identify
the dependency path. See [pnpm supply chain security](https://pnpm.io/supply-chain-security).

## Which version to document

Write for the code in the same branch. Update the explanations and checked
examples together with changes to the library. A local build uses the source
project in the getting-started instructions and shows “Development build”.
Leave `PUBLIC_FLEE_VERSION` unset for everyday work.

The public documentation follows the latest stable FleeNext release.
Keep earlier sources in Git tags. Preview and RC releases never update
the public site. The first publication waits for a verified stable package
on NuGet. See [the rollout checklist](https://github.com/Liwoj/Flee/issues/152).

For a documentation-only correction, start from the revision for the published
version, apply the correction and verify it against the same package.
Preserve the release tag. Carry the correction forward where applicable.

### Migration guides

Keep one page per upgrade path in `docs/site/src/content/docs/migration/`.
The sidebar lists those pages automatically. Include the source and target
products and versions in the title, sidebar label and URL. Pin package
examples to that target independently of `PUBLIC_FLEE_VERSION`. Scope
compatibility statements to the releases they describe.

For a new major version, add a separate guide for its breaking changes.
Keep historical comparisons tied to the versions tested. The
[2.0.1 examples](../examples/migration/flee-2-0-0-to-fleenext-2-0-1.json)
supply the web tables and both [migration runners](../../test/Flee.Migration/Program.cs).
Each row needs expected results or failures for both versions, plus
`issues` (positive issue numbers) or `commits` (full lowercase hashes).
Verify the references on GitHub when adding them. The site checks the
rendered links offline. Use an `action` for operations beyond dynamic
compilation and add its implementation to the shared runner.

The documentation tests launch separate processes for the two assemblies
named `Flee.dll`. Before publication the target uses this branch by default.
A package verification run selects exactly FleeNext 2.0.1 for this guide,
independently of the site's version. **When 2.0.1 ships**, change the
default in [the target project](../../test/Flee.Migration/After/Flee.Migration.After.csproj)
to the pinned package before preparing the next release from master. To exercise that
path explicitly, use `-p:UseFlee201Source=false` once the package is available.

## Verify examples

Use the .NET 10 SDK or a compatible later SDK and the .NET 10 runtime.
Test the current branch from the repository root.

```sh
dotnet test test/Flee.Documentation.Tests -c Release
```

For a release, check out the matching documentation revision first. Enter
the exact published NuGet version without a leading `v`. Check the resolved
reference in the test log. Setting the version only changes the label and
installation command on the site. It does not select a source revision.

```powershell
$version = (Read-Host 'Published FleeNext version').Trim()
if (!$version) { throw 'Missing documentation release version.' }
dotnet test test/Flee.Documentation.Tests -c Release "-p:FleeDocumentationVersion=$version"
if ($LASTEXITCODE) { throw 'Package verification failed.' }
try {
    $env:PUBLIC_FLEE_VERSION = $version
    pnpm --dir docs/site build
    if ($LASTEXITCODE) { throw 'Documentation build failed.' }
} finally {
    Remove-Item Env:PUBLIC_FLEE_VERSION -ErrorAction SilentlyContinue
}
```

## Continuous verification

[Check change impact](../../.github/workflows/change-impact.yml) checks the
full PR diff when `src/Flee/` changes. For each area, either update matching
files or check the corresponding exemption in the PR description.

| Exemption | Matching changes, including removals |
| --- | --- |
| No stable release notes impact | Markdown fragments under `docs/release-notes/next/` |
| No documentation impact | Markdown or MDX in `docs/site/src/content/docs/`, or executable examples and their data under `docs/examples/` |

Use the two lines from the [template](../../.github/PULL_REQUEST_TEMPLATE.md).
An absent box counts as unchecked. Editing the description reruns the assessment
without rebuilding the site. Reviewers check relevance, completeness and XML
comments separately. Run `node --test test/change-impact.test.mjs` locally.

After the workflow has run successfully on the target branch, add **Check
change impact** from GitHub Actions to the required checks for that target.
Keep the existing checks enabled.

[Check documentation](../../.github/workflows/docs.yml) runs for pull
requests and pushes to master and `release/X.Y`. Both example jobs (Windows and Linux) and
the site job report a result on every PR. The site job skips Node setup and
both builds only when Git confirms that no [site inputs](../../tools/Test-DocumentationBuildRequired.ps1)
changed since the PR merge base or across the push. Moves and deletions
count. Missing history triggers full verification.

Manual runs and stable release candidates (including dry runs) always run
all checks. Stable releases use the proposed version for the second build
and require successful checks before drafting or recording the release.
The full site job verifies package signatures, installs with a frozen lockfile, validates the
schemas and generated HTML, queries the built Pagefind index and runs
the release selection tests. To reproduce the additional checks locally,
run `node --test test/docs-release.test.mjs` after installing the site.

## Publishing on GitHub Pages

In the repository settings choose **Pages → Source → GitHub Actions**.
Restrict the `github-pages` environment to `master`. Keep publication
disabled until a release contains this documentation and its workflows.
The site uses `https://liwoj.github.io/Flee/` and no publication branch.

[Publish documentation](../../.github/workflows/pages.yml) listens for
completion of [Prepare release](../../.github/workflows/release.yml).
The release job publishes with `GITHUB_TOKEN`, which
[limits follow-up event triggers](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow).
Publication therefore uses `workflow_run` and checks the original repository,
workflow, branch, conclusion and release record. Dry runs, drafts, failed
runs and superseded releases cannot publish. Pages failures leave the
NuGet release intact.

One CI build uses a synthetic stable version to exercise the publication
template and live checks locally. This artifact stays on the runner.

The selector chooses the highest published stable version by numeric order,
even after a maintenance release on an older line. It checks the original
successful master run and the three revisions in its release record.

- `workflowRevision` identifies the trusted release workflow on master.
- `commit` identifies the package source and must match the release and tag.
- `notesRevision` contains the approved guide and stable notes. It must include
  the package source and be reachable from master or the protected release
  branch for that version. This permits deployment before synchronization.
  Once synchronized, the release branch can be retired.

The workflow summary links the selected guide revision. The selector checks
the release description against the committed notes and compares asset digests
with the record. The verifier also hashes the downloaded package, symbols
and source archive before testing the published package.

The read-only build verifies the GitHub release, package listing, symbols
and signed NuGet contents using the same checks as **Verify release**.
It restores into a fresh directory, compares the downloaded package hash
and runs the examples against the exact package. The deployment job
queues pending deployments and rechecks the selected release and revision
after waiting for the environment and earlier deployments. A superseded
build fails before publishing. Only the deployment job gets Pages and
OIDC write permissions.

### Retry or correct the guide

- Once a release is public and the package and symbols have propagated,
  run **Publish documentation → Run workflow** on `master` to retry. Enter
  the numeric run ID from the successful **Prepare release** URL for the
  highest stable release. Keep the original run available. The selector
  repeats the release and provenance checks. Do not republish the package.
- Before artifact expiry, archive the original `release-record/candidate.json`
  unchanged in a reviewed master PR at `docs/development/release-records/<run-id>.json`.
  Manual runs prefer this copy when present. Compare it with the original
  artifact during review. Never recreate the record from the current branch.
- For a correction, branch from the recorded `notesRevision`. Change only
  `docs/` and the documentation test or sample projects allowed by
  [the selector](../../tools/docs-release.mjs). Verify against the exact
  package. Preserve the reviewed correction commit in the history of the
  protected release line or master. Use a merge commit when necessary.
- In a separate reviewed change on master, set `correction` in
  [pages.json](pages.json) to an object containing `version` without
  the leading v and `revision` with that correction's full lowercase commit SHA.
  CI rejects unknown keys, malformed versions and abbreviated hashes.
  Keep `correction` set to `null` to use the recorded guide revision.
  Dispatch the workflow on master with the original release run ID. The
  selector checks ancestry and the complete diff from `notesRevision`.
  It ignores overrides for other versions. Remove the override after the
  next release includes the fix. Never move a release tag.
- Wait for the live checks on the root, deep links, version, revision,
  stylesheets, scripts and notices. The live job uses the Pagefind client
  from the build artifact to query the deployed index for `2147483647`.
  It expects the migration and error reference pages in the results.
  Before adding the README link, also follow a search result and check
  the licensing link on the public site.

## Add a chapter

Add Markdown or MDX in `docs/site/src/content/docs/` and register the page
in [the sidebar](../site/astro.config.ts). Follow the [reuse terms](../LICENSING.md).
Use [arithmetic](../site/src/content/docs/language/arithmetic.mdx) as a model
for importing named [example groups](../examples/language/arithmetic.json).
Use invariant strings for expected values, including large integers. Set
the culture of the expression separately. For errors specify the compilation
reason or the exception thrown during evaluation. Investigate discrepancies
before changing an expectation.

For one expression with several input sets, use a named entry in `tables`
as in [the tier example](../examples/language/conditional.json). Declare
the input names and types once in `inputs`. Each row supplies exactly those
names in `values` and an expected `result`. NUnit checks each row separately
against the shared `expression` and `resultType`. Render the formula and
rows together with [ExampleTable](../site/src/components/ExampleTable.astro).

The [promotion matrix](../examples/numeric-promotions.json) lists the
right operand types in column order. Each row gives the result types for
one left operand. Use JSON null for a compilation failure with TypeMismatch.
[NumericPromotions](../../test/Flee.Documentation.Tests/NumericPromotions.cs)
checks both operand orders for addition, subtraction, multiplication,
division and remainder. If an operator starts to differ, split the table
or narrow its stated scope before publishing.

For application-specific examples, set `context.sampleOrder` to `true`
to expose [the shared order](../examples/csharp/DeveloperGuide/order.json)
as `order`. The tests and site read the same fixture. Import `OrderFunctions`
or `OrderExtensions` from [Orders.cs](../examples/csharp/DeveloperGuide/Orders.cs)
in `context.imports`. For qualified calls use `context.namedImports`, for
example `{ "math": "System.Math" }`. See [functions.json](../examples/language/functions.json).
Keep the schema's import list and the test type mapping in sync.

For [collection inputs](../examples/language/collections.json), store the
array, list or dictionary as JSON text in the input's `value`. The test
runner deserializes it using the declared collection type. Keep the
`CollectionType` mapping and the schema's input types in sync. Use
[IndexedValues](../site/src/components/IndexedValues.astro) to render
positions from a string or a parsed integer array.

Use [CompareExamples](../site/src/components/CompareExamples.astro) to
compare checked groups side by side. Columns must use the same variable
names, types, values and sample objects. Settings and imports may differ.
The default matches rows by expression.
Use `mode="types"` to show result types, or `mode="expressions"` to pair
different spellings by position and verify that their results and types
agree. See [culture.mdx](../site/src/content/docs/language/culture.mdx).
Pin separators and date patterns in the example context when regional
settings could vary between build machines.

For [troubleshooting](../site/src/content/docs/language/diagnostics.mdx),
use `<Examples group={data.groups.syntax} corrections />`. Put each failing
expression immediately before its successful alternative in the same
group. Both run against the same input definitions and settings. The site
rejects incomplete or reversed pairs.

In [diagnostics.json](../examples/language/diagnostics.json), add a short
`indexMeaning` to exactly one failing example per compiler reason and per
documented runtime exception. This selects the example for the
[error index](../site/src/content/docs/reference/errors.mdx) regardless of
group order. The index uses the same inputs and settings as the test.

Keep the error names as level-three headings. NUnit checks the compilation
reasons against these headings. The site checks rendered anchors for all
errors and settings in the expression schema, including the culture setting
under `ParseCulture`. Link to the lowercase name from other pages.

Write the language guide for .NET developers who know C# and are new
to FleeNext. Use *expression* for the language construct and *formula*
for practical rules such as a shipping calculation. Call out differences
that can change a result or type even when both expressions compile.

For [C# comparisons](../examples/language/csharp.json), add one FleeNext
expression per group and record the expected C# value and type under
`csharp`. Use the group key for a single-line switch arm in
[Comparisons.cs](../examples/csharp/Language/Comparisons.cs). The site reads
that line from the compiled sample's source. NUnit checks both languages
against their own expected results. Use `evaluationError` in place of
`result` and `type` for a runtime exception on either side. Read C# inputs
through the typed properties in `Comparisons` so both languages use the
same group settings. The discount example uses the shared order fixture
and tests all combinations of membership and product presence.

Keep C# examples in Expression Language focused on expression semantics.
Explain the effect of host settings and imports there. Put context setup,
compilation API choices and variable registration in the Developer Guide.

The Getting Started tests run the installation check and the shipping
example as separate console programs. Each program links the exact source
shown on its page. The tests compare invariant output with the displayed
text files. Keep [package metadata](../examples/package-info.json) aligned
with `Flee.csproj`. For each application TFM in `applications`, record the
selected build and the operating systems covered by the CI test job.
NUnit checks the nearest build with NuGet's framework reducer and runs
[DeploymentCheck.cs](../examples/csharp/Reference/DeploymentCheck.cs).
The Windows .NET 10 [consumer check](../../test/Test-Consumer.ps1) publishes
the same class with each of the two entry points in `examples/csharp/Reference/`.
Keep the publishes separate so preserving all of `Math` cannot mask a missing
overload in the narrower example. The site compares both rendered snippets
with those source files and checks coverage against the test matrix in
[ci.yml](../../.github/workflows/ci.yml). Keep one-off publish results
separate from that matrix and repeat them before changing the deployment
guidance.
The site checks installation commands for development and release versions
and verifies the selected variant in the rendered pages.

The Cookbook sidebar is generated from `docs/site/src/content/docs/cookbook/`.
Give each recipe a task-oriented title, a complete example under
`docs/examples/csharp/Cookbook/` and an observable result. Add a dedicated fixture in
[Flee.Documentation.Tests](../../test/Flee.Documentation.Tests/), for example
[RuleValidationTests.cs](../../test/Flee.Documentation.Tests/RuleValidationTests.cs).
Keep shared example data beside the C# source and copy it to the test output
in the test project. The site check looks for each cookbook source in exactly
one rendered recipe. Check the rendered result rows in
[check-output.mjs](../site/check-output.mjs) against the same data.

Put complete C# samples in `docs/examples/csharp/`. Import them with
`?raw` and check their behavior in the NUnit project. Keep test assertions
out of the sample. Review the browser output and update the
[third-party notices](../site/public/third-party-notices.txt) when shipped
assets change.
