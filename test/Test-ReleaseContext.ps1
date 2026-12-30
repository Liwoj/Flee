#Requires -Version 7.4
# Run in its own pwsh process so simulated dispatch variables stay local.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:GITHUB_REPOSITORY = 'Liwoj/Flee'
$env:GITHUB_REF = 'refs/heads/master'
$env:GITHUB_EVENT_NAME = 'workflow_dispatch'
$gitExecutable = Get-Command git -CommandType Application | Select-Object -First 1 -ExpandProperty Source
$env:GITHUB_SHA = & $gitExecutable -C $root rev-parse HEAD
$pin = $env:GITHUB_SHA
$live = $pin
$missingDefault = $false
$status = 'ahead'
$protected = $true
$strict = $true
$app = 15368
$contexts = 'commits', 'package', 'csharp-style (ubuntu-latest)', 'csharp-style (windows-latest)',
    'test (ubuntu-latest, net10.0)', 'test (ubuntu-latest, net11.0)', 'test (windows-latest, net10.0)',
    'test (windows-latest, net11.0)', 'test (windows-latest, net48)'

function git {
    if ($args[2] -eq 'show-ref') { return $pin }
    if ($args[2] -eq 'ls-remote') {
        if ($args[3] -cne 'https://github.com/Liwoj/Flee.git') { throw 'Unexpected release remote.' }
        if ($missingDefault) { return "$pin`trefs/heads/master" }
        return "$pin`tHEAD", "$pin`trefs/heads/master"
    }
    & $gitExecutable @args
}

function gh($Command, $Path) {
    switch -Regex ($Path) {
        '^repos/Liwoj/Flee/rules/branches/(master|release%2F2\.0)$' {
            $rules = @('creation','deletion','non_fast_forward','pull_request') | ForEach-Object { @{type=$_} }
            $rules += @{type='required_status_checks'; parameters=@{
                strict_required_status_checks_policy=$strict
                required_status_checks=@($contexts | ForEach-Object { @{context=$_; integration_id=$app} })
            }}
            ConvertTo-Json -InputObject $rules -Depth 6
        }
        '^repos/Liwoj/Flee/branches/(master|release%2F2\.0)$' {
            @{ name=[Uri]::UnescapeDataString($Matches[1]); protected=$protected; commit=@{sha=$live} } | ConvertTo-Json
        }
        '^repos/Liwoj/Flee/compare/' {
            @{ status=$status; merge_base_commit=@{sha=$pin} } | ConvertTo-Json
        }
        default { throw "Unexpected request $Command $Path" }
    }
}

function Test-Context([bool]$Valid) {
    try { & "$root/tools/Test-ReleaseContext.ps1" -Branch release/2.0 -Commit $pin -NotesRevision $pin }
    catch {
        if ($Valid) { throw }
        return
    }
    if (!$Valid) { throw "Expected rejection at $($MyInvocation.Line)" }
}
Test-Context $true
$missingDefault = $true
Test-Context $false
$missingDefault = $false
$protected = $false
Test-Context $false
$protected = $true
$strict = $false
Test-Context $false
$strict = $true
$app = 1
Test-Context $false
$app = 15368
$live = 'b' * 40
Test-Context $true
$status = 'diverged'
Test-Context $false
$status = 'ahead'
$env:GITHUB_REF = 'refs/heads/release/2.0'
Test-Context $false
Write-Host 'Release context checks passed.'
