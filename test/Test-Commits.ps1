#Requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'Range')]
param(
    [Parameter(ParameterSetName = 'Range')][string]$Base = 'origin/master',
    [Parameter(ParameterSetName = 'Range')][string]$Head = 'HEAD',
    [Parameter(ParameterSetName = 'Hook', Mandatory)][string]$MessageFile
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$isHook = $PSCmdlet.ParameterSetName -eq 'Hook'

if ($isHook) {
    $merge = git -C $root rev-parse --path-format=absolute --git-path MERGE_HEAD
    if ($LASTEXITCODE) { throw 'Cannot determine merge state.' }
    if (Test-Path -LiteralPath $merge) { return }
}

$convco = & "$root/tools/Restore-Tools.ps1" -Tool convco -CheckOnly
if ($isHook) {
    (Get-Content -LiteralPath $MessageFile -Raw) | & $convco check -C $root --from-stdin --strip
    exit $LASTEXITCODE
}

# On the first push of a branch, GitHub supplies an all-zero previous revision.
if ($Base -match '^0{40}$') { $Base = 'f3b4fe20653f8ab13657e136755c1885cf8fde7e' }
& $convco check -C $root "$Base..$Head"
if ($LASTEXITCODE) { throw "Commit validation failed in $Base..$Head." }
