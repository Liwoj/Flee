#Requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidateSet('net48', 'net10.0', 'net11.0')][string]$Framework,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$PublishedHash
)

$ErrorActionPreference = 'Stop'
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
$reports = "$Output/reports/$Framework"
$asset = if ($Framework -eq 'net48') { 'netstandard2.0' } else { 'net10.0' }
$null = New-Item $reports -ItemType Directory -Force
$work = "$Output/consumer/$Framework"
$packages = "$Output/packages/$Framework"
$null = New-Item $work -ItemType Directory
$null = New-Item $packages -ItemType Directory
Copy-Item "$PSScriptRoot/Consumer/Consumer.csproj", "$PSScriptRoot/Consumer/Program.cs" $work
if ($PublishedHash) {
    $source = 'https://api.nuget.org/v3/index.json'
    "<configuration><packageSources><clear /><add key='nuget.org' value='$source' /></packageSources></configuration>" |
        Set-Content "$work/NuGet.Config" -Encoding utf8NoBOM
    $expectedHash = $PublishedHash
} else {
    $package = Get-Item -LiteralPath "$Output/package/FleeNext.$Version.nupkg"
    $null = New-Item "$work/feed" -ItemType Directory
    Copy-Item "$PSScriptRoot/Consumer/NuGet.Config" $work
    Copy-Item -LiteralPath $package.FullName -Destination "$work/feed"
    $expectedHash = (Get-FileHash $package.FullName).Hash
}
$log = "$reports/consumer.log"
dotnet build "$work/Consumer.csproj" -c Release "-p:ConsumerFramework=$Framework" "-p:FleeVersion=$Version" `
    "-p:RestoreConfigFile=$work/NuGet.Config" "-p:RestorePackagesPath=$packages" -p:RestoreNoHttpCache=true *> $log
if ($LASTEXITCODE) {
    Get-Content $log -Tail 30
    throw "Consumer build failed on $Framework."
}

$folder = "$packages/fleenext/$Version"
$restored = "$folder/fleenext.$Version.nupkg"
if ((Get-FileHash $restored).Hash -ne $expectedHash) { throw 'Restored a different package.' }
if ($PublishedHash -and (Get-Content "$folder/.nupkg.metadata" -Raw | ConvertFrom-Json).source -cne $source) {
    throw 'Expected a fresh restore from NuGet.org.'
}
$bin = "$work/bin/Release/$Framework"
$zip = [IO.Compression.ZipFile]::OpenRead($restored)
try {
    $stream = $zip.GetEntry("lib/$asset/Flee.dll").Open()
    try { $expected = Get-FileHash -InputStream $stream } finally { $stream.Dispose() }
} finally { $zip.Dispose() }
if ($expected.Hash -ne (Get-FileHash "$bin/Flee.dll").Hash) { throw "Wrong DLL for $Framework." }

"Consumer $Framework using FleeNext $Version lib/$asset/Flee.dll" | Tee-Object -FilePath $log -Append
if ($Framework -eq 'net48') { & "$bin/Consumer.exe" | Tee-Object -FilePath $log -Append }
else { dotnet "$bin/Consumer.dll" | Tee-Object -FilePath $log -Append }
if ($LASTEXITCODE) { throw "Consumer failed on $Framework." }

if ($env:GITHUB_STEP_SUMMARY) {
    "Passed on $Framework with FleeNext $Version using lib/$asset/Flee.dll." >> $env:GITHUB_STEP_SUMMARY
}
