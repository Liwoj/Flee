# Working on the documentation site

Run these commands from the repository root. Use the Node version in
[.node-version](../site/.node-version) and the pnpm version in
[package.json](../site/package.json).

```sh
pnpm --dir docs/site install --frozen-lockfile
pnpm --dir docs/site build
pnpm --dir docs/site preview
```

Open the printed address under `/Flee/`. Use the built preview to check
Pagefind. Try searching for `UInt64` and following the result to Arithmetic
and precedence. For live editing run `pnpm --dir docs/site dev`.

## Verify examples

Use the .NET 10 SDK or a compatible later SDK and the .NET 10 runtime.
Run the first command for local sources. The PowerShell block below verifies
the package named by the guide. Check the resolved reference in the build log.

```sh
dotnet test test/Flee.Documentation.Tests -c Release
```

```powershell
$version = (Get-Content docs/site/src/release.json -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop).version
if ([string]::IsNullOrWhiteSpace($version)) { throw 'Missing documentation release version.' }
dotnet test test/Flee.Documentation.Tests -c Release "-p:FleeDocumentationVersion=$version"
```

## Add a chapter

Add Markdown or MDX in `docs/site/src/content/docs/` and register the page
in [the sidebar](../site/astro.config.ts). Follow the [reuse terms](../LICENSING.md).
Use [arithmetic](../site/src/content/docs/language/arithmetic.mdx) as a model
for importing named [example groups](../examples/language/arithmetic.json).
Use invariant strings for expected values, including large integers. Set
the culture of the expression separately. For errors specify the compilation
reason or the exception thrown during evaluation. Investigate discrepancies
before changing an expectation.

The first-expression test runs the linked Program.cs as a console application and
compares its invariant output with the same output.txt shown in the guide.

Put complete C# samples in `docs/examples/csharp/`. Import them with
`?raw` and check their behavior in the NUnit project. Keep test assertions
out of the sample. Review the browser output and update the
[third-party notices](../site/public/third-party-notices.txt) when shipped
assets change.
