#Requires -Version 7.4
[CmdletBinding()]
param(
    [switch]$All,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$verify = if ($Check) { '--verify-no-changes' }
# IDE0005 can remove imports needed only by another target framework.
$diagnostics = 'IDE0011','IDE0161','IDE0065','IDE0040','IDE0003','IDE0049',
    'IDE0007','IDE0008','IDE0036','IDE0062','IDE0021'

function Get-GitPaths {
    # Git's NUL-delimited output preserves spaces and non-ASCII names.
    $output = git -c core.quotepath=false @args
    if ($LASTEXITCODE) { throw 'Cannot enumerate C# files.' }
    ($output -join "`n").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
}

function Invoke-Formatter {
    & dotnet format @args
    if ($LASTEXITCODE) {
        throw 'C# formatting failed. Run ./tools/Format-CSharp.ps1, review and stage the intended changes.'
    }
}

Push-Location $root
try {
    if ($All) {
        $paths = Get-GitPaths ls-files -z -- '*.cs'
    } else {
        $paths = @(
            Get-GitPaths diff HEAD --name-only --diff-filter=ACMRT -z -- '*.cs'
            Get-GitPaths ls-files --others --exclude-standard -z -- '*.cs'
        )
    }

    $files = @($paths | Where-Object { $_ -and $_ -notlike '*.Designer.cs' } | Sort-Object -Unique)
    if (!$files.Count) { return }

    $sdk = dotnet --version
    if ($LASTEXITCODE -or $sdk -notmatch '^11\.') {
        throw 'C# formatting uses .NET SDK 11 (dotnet format --framework).'
    }

    # Use one target to avoid merging conflicting edits from multiple Roslyn workspaces.
    # Shared and linked files have one formatting owner. Keep standalone examples independent
    # of imports supplied by the documentation test harness.
    $owners = [ordered]@{
        'src/Flee/Flee.csproj' = '^src/Flee/'
        'test/Flee.Test/Flee.Test.csproj' = '^test/(Flee\.Test|Shared)/'
        'test/Flee.Documentation.Tests/Flee.Documentation.Tests.csproj' = '^test/Flee\.Documentation\.Tests/'
        'benchmarks/Flee.Benchmarks/Flee.Benchmarks.csproj' = '^benchmarks/Flee\.Benchmarks/'
    }
    foreach ($project in $owners.Keys) {
        $selection = @($files -match $owners[$project])
        if (!$selection.Count) { continue }
        $options = @('style', $project, '--framework', 'net10.0', '--diagnostics') + $diagnostics +
            @('--include') + $selection
        if ($verify) { $options += $verify }
        Invoke-Formatter @options
    }

    $options = @('whitespace', '.', '--folder', '--include') + $files
    if ($verify) { $options += $verify }
    Invoke-Formatter @options

    # Roslyn preserves extra blank lines at file boundaries. Leave interior literal text alone.
    foreach ($file in $files) {
        $path = (Resolve-Path -LiteralPath $file).Path
        $text = [IO.File]::ReadAllText($path)
        $normalized = $text.Trim([char[]]"`r`n")
        if ($normalized.Length) { $normalized += "`n" }
        if ($text -cne $normalized) {
            if ($verify) { throw "Remove extra boundary lines or add the final LF in $file." }
            [IO.File]::WriteAllText($path, $normalized)
        }
    }
} finally {
    Pop-Location
}
