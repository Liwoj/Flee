#Requires -Version 7.4
# Verify formatting preserves imports used by another target framework.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repo = Join-Path $root ".scratch/style-test-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path "$repo/tools", "$repo/src/Flee"
Push-Location $repo
try {
    git init --quiet
    if ($LASTEXITCODE) { throw 'Cannot initialize fixture.' }
    Copy-Item "$root/tools/Format-CSharp.ps1" tools/
    Copy-Item "$root/.editorconfig" .
    # Keep C# files LF when checkout-index runs with core.autocrlf=true.
    Copy-Item "$root/.gitattributes" .
    Set-Content src/Flee/Flee.csproj '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFrameworks>net10.0;net11.0</TargetFrameworks></PropertyGroup></Project>'
    $file = 'src/Flee/ConditionalImport.cs'
    # The formatter sees net10.0. Removing System would break the other target.
    $good = @'
using System;

namespace Flee;

internal class Example
{
#if NET11_0
    internal static Type GetTypeInfo() => typeof(Example);
#endif
}
'@.Replace("`r`n", "`n") + "`n"
    Set-Content $file $good -NoNewline
    git add -- src
    if ($LASTEXITCODE) { throw 'Cannot track fixture sources.' }
    ./tools/Format-CSharp.ps1 -All
    if ((Get-Content $file -Raw) -cne $good) { throw 'Formatting changed a conditional import.' }
    dotnet build src/Flee -v:q
    if ($LASTEXITCODE) { throw 'Formatted code must build for both targets.' }
} finally {
    Pop-Location
    $resolved = (Resolve-Path -LiteralPath $repo).Path
    if ((Split-Path $resolved -Parent) -eq (Join-Path $root '.scratch') -and
        (Split-Path $resolved -Leaf) -match '^style-test-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
