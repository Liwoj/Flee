#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('convco', 'git-cliff')][string]$Tool = 'convco',
    [switch]$CheckOnly
)

# Both modes return the verified executable path. Hooks must never download tools.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$manifest = Get-Content "$PSScriptRoot/versions.json" -Raw | ConvertFrom-Json
$Tool = $Tool.ToLowerInvariant()
$version = $manifest.$Tool.version
$platform = if ($IsWindows) { 'win-x64' } elseif ($IsLinux) { 'linux-x64' }
if (!$platform -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'Tool restore supports Windows x64 and Linux x64.'
}
$asset = $manifest.$Tool.platforms.$platform
$directory = "$root/.tools/$Tool/$version"
$executable = if ($IsWindows) { "$Tool.exe" } else { $Tool }
$path = "$directory/$executable"

if ((Test-Path -LiteralPath $path -PathType Leaf) -and
    (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $asset.binarySha256) {
    if ($IsWindows) { return $path }
    test -x $path
    if ($LASTEXITCODE -eq 0) { return $path }
}
if ($CheckOnly) {
    throw "$Tool $version is missing or damaged. Run ./tools/Restore-Tools.ps1 -Tool $Tool"
}

if ($Tool -eq 'git-cliff') {
    $folder = "git-cliff-$version"
    $extension = if ($IsWindows) { 'zip' } else { 'tar.gz' }
    $url = "https://github.com/orhun/git-cliff/releases/download/v$version/$folder-$($asset.target).$extension"
} else {
    $folder = "convco-v$version-$($asset.target)"
    $url = "https://github.com/convco/convco/releases/download/v$version/$folder.tar.gz"
}
$stage = Join-Path $directory ([guid]::NewGuid().ToString())
$stage = (New-Item -ItemType Directory -Path $stage).FullName
try {
    Write-Host "Restoring $Tool $version for $platform"
    Invoke-WebRequest -Uri $url -OutFile "$stage/archive"
    if ((Get-FileHash "$stage/archive" -Algorithm SHA256).Hash -ne $asset.archiveSha256) {
        throw "Archive checksum mismatch for $url"
    }
    tar -xf "$stage/archive" -C $stage --strip-components=1 "$folder/$executable"
    if ($LASTEXITCODE) { throw "Cannot extract $executable." }
    if ((Get-FileHash "$stage/$executable" -Algorithm SHA256).Hash -ne $asset.binarySha256) {
        throw "Executable checksum mismatch for $executable."
    }
    $reported = & "$stage/$executable" --version
    if ($LASTEXITCODE -or $reported -cne "$Tool $version") {
        throw "Expected $Tool $version, got '$reported'."
    }
    [IO.File]::Move("$stage/$executable", $path, $true)
    $path
}
finally {
    try {
        if ([IO.Directory]::Exists($stage)) {
            [IO.Directory]::Delete($stage, $true)
        }
    } catch {
        Write-Warning "Could not clean up $stage. $($_.Exception.Message)"
    }
}
