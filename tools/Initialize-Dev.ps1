#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if ((git --version) -notmatch 'git version (\d+\.\d+)' -or [version]$Matches[1] -lt [version]'2.54') {
    throw 'Config-based hooks require Git 2.54 or later.'
}

& "$PSScriptRoot/Restore-Tools.ps1"
$command = 'pwsh -NoLogo -NoProfile -NonInteractive -File ./test/Test-Commits.ps1 -MessageFile'
git -C $root config --local hook.flee-commits.command $command
if ($LASTEXITCODE) { throw 'Cannot configure the commit message command.' }
git -C $root config --local hook.flee-commits.event commit-msg
if ($LASTEXITCODE) { throw 'Cannot register the commit-msg hook.' }
git -C $root hook list --show-scope commit-msg
if ($LASTEXITCODE) { throw 'Cannot list commit-msg hooks.' }
