# Code coverage

Open the [CI workflow](https://github.com/Liwoj/Flee/actions/workflows/ci.yml)
and select the run for your commit or pull request. Under **Artifacts**, download
**coverage**. Extract the entire archive and open `index.html`. The summary
shows covered and total lines and branches. Select a class to inspect the
highlighted source. The archive also contains `coverage.cobertura.xml`.

The HTML report uses the Ubuntu .NET 10 Debug run. Each runtime job shows
line and branch percentages in its summary. CI checks that Coverlet collected
data for `Flee.dll` and sets no minimum percentage. The NUnit suite runs
separately from benchmarks. Release tests use the DLL from the candidate
package without instrumentation.

## Generate a local report

From the repository root, use PowerShell 7 and the .NET 10 SDK. This works
with local source changes and does not require building a NuGet package.

```powershell
$out = Join-Path .scratch ([guid]::NewGuid().ToString())
dotnet test test/Flee.Test/Flee.Test.csproj -c Debug -p:FleeTestFramework=net10.0 `
    -p:GeneratePackageOnBuild=false --results-directory "$out/results" `
    --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[Flee]*"
if ($LASTEXITCODE) { throw 'Tests failed.' }
$xml = Get-ChildItem -LiteralPath "$out/results" -Depth 1 -Filter coverage.cobertura.xml
./test/New-CoverageReport.ps1 -Cobertura $xml.FullName -Output "$out/coverage"
```

Open `$out/coverage/index.html`. The script restores the version of
ReportGenerator pinned in the [local tool manifest](../../.config/dotnet-tools.json).
When [verifying a candidate](releasing.md#verify-the-candidate), pass
`-HtmlCoverage` to the .NET 10 invocation of `Test-Runtime.ps1` to reuse
that run's coverage data.
