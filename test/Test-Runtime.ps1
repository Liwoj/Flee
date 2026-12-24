#Requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidateSet('net48', 'net10.0', 'net11.0')][string]$Framework,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [switch]$HtmlCoverage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
$reports = "$Output/reports/$Framework"
$asset = if ($Framework -eq 'net48') { 'netstandard2.0' } else { 'net10.0' }
$null = New-Item $reports -ItemType Directory -Force
$package = Get-Item -LiteralPath "$Output/package/FleeNext.$Version.nupkg"

# Keep Debug coverage and run the Release suite against the actual candidate.
$assembly = "$reports/Flee.dll"
$zip = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("lib/$asset/Flee.dll"), $assembly) }
finally { $zip.Dispose() }

foreach ($config in 'Debug', 'Release') {
    $log = "$reports/$config.log"
    $trx = "$reports/$config.trx"
    if (Test-Path -LiteralPath $trx) { throw "Use a fresh output directory. $trx already exists." }
    $reference = if ($config -eq 'Release') { $assembly } else { '' }
    $coverageArgs = @()
    if ($config -eq 'Debug') {
        $coverageArgs = @('--collect:XPlat Code Coverage', '--',
            'DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include=[Flee]*')
    }
    dotnet test "$PSScriptRoot/Flee.Test/Flee.Test.csproj" "-p:FleeTestAssembly=$reference" -c $config "-p:FleeTestFramework=$Framework" `
        -p:GeneratePackageOnBuild=false --results-directory $reports --logger "trx;LogFileName=$config.trx" @coverageArgs 2>&1 |
        Set-Content -LiteralPath $log
    if ($LASTEXITCODE) {
        Get-Content -LiteralPath $log -Tail 30
        throw "$config tests failed on $Framework."
    }
    $counts = ([xml][IO.File]::ReadAllText($trx)).TestRun.ResultSummary.Counters
    if ([int]$counts.passed -lt 1) { throw "No passing tests on $Framework in $config." }

    $expected = if ($config -eq 'Release') { Get-FileHash -LiteralPath $assembly }
                else { Get-FileHash -LiteralPath "$root/src/Flee/bin/Debug/$asset/Flee.dll" }
    $actual = Get-FileHash -LiteralPath "$PSScriptRoot/Flee.Test/bin/$config/$Framework/Flee.dll"
    if ($actual.Hash -ne $expected.Hash) { throw "Expected $asset in the $Framework test output." }
    "$config $Framework using $asset. Passed $($counts.passed) of $($counts.total) tests." | Add-Content -LiteralPath $log -PassThru

    if ($config -eq 'Debug') {
        # Coverlet writes one level below the results directory. TRX keeps another copy deeper in its attachments.
        $files = @(Get-ChildItem -LiteralPath $reports -Depth 1 -File -Filter 'coverage.cobertura.xml')
        if ($files.Count -ne 1) { throw "Expected one coverage report for $Framework." }
        $coverageFile = $files[0].FullName
        $coverage = ([xml][IO.File]::ReadAllText($coverageFile)).coverage
        $packages = @($coverage.packages.package)
        if ($packages.Count -ne 1 -or $packages[0].name -cne 'Flee' -or
            [int]$coverage.'lines-covered' -lt 1 -or [int]$coverage.'branches-covered' -lt 1) {
            throw "Expected coverage of Flee.dll for $Framework."
        }
        $lines = [int]$coverage.'lines-covered' / [int]$coverage.'lines-valid'
        $branches = [int]$coverage.'branches-covered' / [int]$coverage.'branches-valid'
        $summary = [string]::Format([Globalization.CultureInfo]::InvariantCulture,
            "Flee.dll coverage (Debug, $Framework) — {0:P2} lines, {1:P2} branches.", $lines, $branches)
        $summary | Add-Content -LiteralPath $log -PassThru
        if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "- $summary" }
    }
}

& "$PSScriptRoot/Test-Consumer.ps1" -Framework $Framework -Version $Version -Output $Output

if ($HtmlCoverage) {
    & "$PSScriptRoot/New-CoverageReport.ps1" -Cobertura $coverageFile -Output "$Output/coverage"
}
