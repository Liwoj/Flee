#Requires -Version 7.0
param(
    [string]$Base = 'origin/master',
    [string]$Head = 'HEAD'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if ($Base -match '^0{40}$') { $Base = 'f3b4fe20653f8ab13657e136755c1885cf8fde7e' }

$commits = @(git -C $root log --no-merges --format='%h %s' "$Base..$Head" --)
if ($LASTEXITCODE) { throw "Cannot read commits in $Base..$Head" }

$types = 'feat|fix|perf|build|chore|ci|docs|refactor|revert|style|test'
$invalid = @($commits -cnotmatch "^[0-9a-f]+ ($types)(\([^()]+\))?!?: \S")
if ($invalid.Count) {
    throw "Expected type(scope): subject or type: subject in $Base..$Head.`n$($invalid -join "`n")"
}
"Checked $($commits.Count) non-merge commits in $Base..$Head."
