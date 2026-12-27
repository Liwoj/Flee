# Shared by the release proposal and the PR preview. Both use the same
# git-cliff configuration for classification and rendering.
function Get-ReleaseRange($Repository, $Range) {
    $cliff = & "$PSScriptRoot/Restore-Tools.ps1" -Tool git-cliff -CheckOnly
    $options = @('--offline', '--no-exec', '--config', "$PSScriptRoot/../cliff.toml",
        '--repository', $Repository, '--ignore-tags', '.*')
    $json = & $cliff @options --context $range
    if ($LASTEXITCODE) { throw "Cannot parse $range." }
    $releases = @($json | ConvertFrom-Json)
    if ($releases.Count -gt 1) { throw "Expected a single release for $range." }
    $changes = $releases.commits

    [pscustomobject]@{
        Commits = @($changes | Where-Object { $_ })
        Bump = Get-MinimumBump $changes
        Cliff = $cliff
        Options = $options
        Range = $Range
    }
}

function Get-MinimumBump($Changes) {
    if (!$changes) {
        'none'
    } elseif ($changes.breaking -contains $true) {
        'major'
    } elseif ($changes.group -contains 'Features') {
        'minor'
    } else {
        'patch'
    }
}

function Get-StableVersion([version]$Previous, $Bump) {
    switch ($Bump) {
        'major' { "$($previous.Major + 1).0.0" }
        'minor' { "$($previous.Major).$($previous.Minor + 1).0" }
        'patch' { "$($previous.Major).$($previous.Minor).$($previous.Build + 1)" }
    }
}

function Format-ReleaseNotes($Changes, $Version) {
    $cliff = $Changes.Cliff
    $options = $Changes.Options
    $range = $Changes.Range
    $markdown = & $cliff @options --tag "v$version" $range
    if ($LASTEXITCODE -or !$markdown) { throw "Cannot render release notes for $version." }
    ($markdown -join "`n").Trim() + "`n"
}
