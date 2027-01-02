#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$Packages,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Reports,
    [ValidateSet('net8.0', 'net9.0', 'net10.0')][string[]]$Frameworks = @('net8.0', 'net10.0')
)

$ErrorActionPreference = 'Stop'

# Share the ordinary consumer's verified candidate feed and isolated package cache.
foreach ($framework in $Frameworks) {
    $project = "$Work/diagnostics/$framework"
    $null = New-Item $project -ItemType Directory
    Copy-Item -LiteralPath "$PSScriptRoot/ConsumerDiagnostics/ConsumerDiagnostics.csproj",
        "$PSScriptRoot/ConsumerDiagnostics/Program.cs" -Destination $project
    $log = "$Reports/diagnostics-$framework.log"
    dotnet build "$project/ConsumerDiagnostics.csproj" -c Release "-p:ConsumerFramework=$framework" `
        "-p:FleeVersion=$Version" "-p:RestoreConfigFile=$Work/NuGet.Config" "-p:RestorePackagesPath=$Packages" `
        -p:RestoreNoHttpCache=true *> $log
    if ($LASTEXITCODE) {
        Get-Content -LiteralPath $log -Tail 30
        throw "Diagnostic consumer build failed on $framework."
    }

    $asset = if ($framework -eq 'net10.0') { 'net10.0' } else { 'net6.0' }
    $assets = Get-Content -LiteralPath "$project/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    $candidate = $assets.targets[$framework]["FleeNext/$Version"]
    foreach ($kind in 'compile', 'runtime') {
        if (!$candidate[$kind].ContainsKey("lib/$asset/Flee.dll")) { throw "Wrong $kind asset on $framework." }
    }

    $sarif = Get-Content -LiteralPath "$project/diagnostics.sarif" -Raw | ConvertFrom-Json -AsHashtable
    foreach ($id in 'IL3050', 'IL2026') {
        $expected = @(Select-String -LiteralPath "$project/Program.cs" -Pattern "//.*\b$id\b" |
            ForEach-Object { $_.LineNumber })
        if (!$expected.Count) { throw "No expected $id call sites." }
        $actual = @(
            foreach ($result in $sarif.runs.results) {
                if ($result.ruleId -ne $id) { continue }
                $location = $result.locations[0].physicalLocation
                if ($location.artifactLocation.uri -notmatch '/Program\.cs$') { throw "Unexpected $id outside Program.cs." }
                $location.region.startLine
            }
        )
        $difference = Compare-Object $expected $actual
        if ($difference) {
            throw "$framework $id in Program.cs expected on lines [$expected], found on [$actual]."
        }
        "$framework lib/$asset/Flee.dll passed $id checks on lines [$expected]." | Add-Content -LiteralPath $log -PassThru
    }
}
