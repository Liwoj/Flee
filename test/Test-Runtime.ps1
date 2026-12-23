#Requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidateSet('net48', 'net10.0', 'net11.0')][string]$Framework,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output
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
    if (Test-Path $trx) { throw "Use a fresh output directory. $trx already exists." }
    $reference = if ($config -eq 'Release') { $assembly } else { '' }
    dotnet test "$PSScriptRoot/Flee.Test/Flee.Test.csproj" "-p:FleeTestAssembly=$reference" -c $config "-p:FleeTestFramework=$Framework" `
        -p:GeneratePackageOnBuild=false --results-directory $reports --logger "trx;LogFileName=$config.trx" *> $log
    if ($LASTEXITCODE) {
        Get-Content $log -Tail 30
        throw "$config tests failed on $Framework."
    }
    $counts = ([xml][IO.File]::ReadAllText($trx)).TestRun.ResultSummary.Counters
    if ([int]$counts.passed -lt 1) { throw "No passing tests on $Framework in $config." }

    $expected = if ($config -eq 'Release') { Get-FileHash $assembly }
                else { Get-FileHash "$root/src/Flee/bin/Debug/$asset/Flee.dll" }
    $actual = Get-FileHash "$PSScriptRoot/Flee.Test/bin/$config/$Framework/Flee.dll"
    if ($actual.Hash -ne $expected.Hash) { throw "Expected $asset in the $Framework test output." }
    "$config $Framework using $asset. Passed $($counts.passed) of $($counts.total) tests." | Tee-Object -FilePath $log -Append
}

& "$PSScriptRoot/Test-Consumer.ps1" -Framework $Framework -Version $Version -Output $Output
