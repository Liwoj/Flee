#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('convco')][string]$Tool = 'convco',
    [switch]$CheckOnly
)

# Both modes return the verified executable path. Hooks must never download tools.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$manifest = Get-Content "$PSScriptRoot/versions.json" -Raw | ConvertFrom-Json
$version = $manifest.$Tool.version
$platform = if ($IsWindows) { 'win-x64' } elseif ($IsLinux) { 'linux-x64' }
if (!$platform -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'Convco restore supports Windows x64 and Linux x64.'
}
$asset = $manifest.$Tool.platforms.$platform
$directory = "$root/.tools/convco/$version"
$executable = if ($IsWindows) { 'convco.exe' } else { 'convco' }
$path = "$directory/$executable"

if ((Test-Path -LiteralPath $path -PathType Leaf) -and
    (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $asset.binarySha256) {
    if ($IsWindows) { return $path }
    test -x $path
    if ($LASTEXITCODE -eq 0) { return $path }
}
if ($CheckOnly) {
    throw "Convco $version is missing or damaged. Run ./tools/Restore-Tools.ps1"
}

$stem = "convco-v$version-$($asset.target)"
$url = "https://github.com/convco/convco/releases/download/v$version/$stem.tar.gz"
$stage = "$directory/$([guid]::NewGuid())"
$null = New-Item -ItemType Directory -Path $stage
try {
    Write-Host "Restoring Convco $version for $platform"
    Invoke-WebRequest -Uri $url -OutFile "$stage/archive.tar.gz"
    if ((Get-FileHash "$stage/archive.tar.gz" -Algorithm SHA256).Hash -ne $asset.archiveSha256) {
        throw "Archive checksum mismatch for $url"
    }
    tar -xzf "$stage/archive.tar.gz" -C $stage --strip-components=1 "$stem/$executable"
    if ($LASTEXITCODE) { throw "Cannot extract $executable." }
    if ((Get-FileHash "$stage/$executable" -Algorithm SHA256).Hash -ne $asset.binarySha256) {
        throw "Executable checksum mismatch for $executable."
    }
    $reported = & "$stage/$executable" --version
    if ($LASTEXITCODE -or $reported -cne "convco $version") {
        throw "Expected Convco $version, got '$reported'."
    }
    [IO.File]::Move("$stage/$executable", $path, $true)
    $path
}
finally {
    [IO.File]::Delete("$stage/archive.tar.gz")
    [IO.File]::Delete("$stage/$executable")
    [IO.Directory]::Delete($stage)
}
