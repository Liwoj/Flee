#Requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidateSet('net48', 'net10.0', 'net11.0')][string]$Framework,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$PublishedHash
)

$ErrorActionPreference = 'Stop'

function Get-Int32StaticMethodCount([string]$Directory) {
    # Inspect the published metadata externally so the check cannot keep methods alive.
    $pe = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead("$Directory/System.Private.CoreLib.dll"))
    try {
        $reader = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        foreach ($handle in $reader.TypeDefinitions) {
            $type = $reader.GetTypeDefinition($handle)
            if ($reader.GetString($type.Name) -cne 'Int32' -or $reader.GetString($type.Namespace) -cne 'System') { continue }
            $count = 0
            foreach ($method in $type.GetMethods()) {
                $flags = $reader.GetMethodDefinition($method).Attributes
                if (($flags -band [Reflection.MethodAttributes]::Static) -and
                    ($flags -band [Reflection.MethodAttributes]::MemberAccessMask) -eq [Reflection.MethodAttributes]::Public) {
                    $count++
                }
            }
            return $count
        }
        throw "System.Int32 not found in $Directory."
    } finally { $pe.Dispose() }
}

$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
$reports = "$Output/reports/$Framework"
$asset = if ($Framework -eq 'net48') { 'netstandard2.0' } else { 'net10.0' }
$null = New-Item $reports -ItemType Directory -Force
$work = "$Output/consumer/$Framework"
$packages = "$Output/packages/$Framework"
$null = New-Item $work -ItemType Directory
$null = New-Item $packages -ItemType Directory
Copy-Item -LiteralPath "$PSScriptRoot/Consumer/Consumer.csproj", "$PSScriptRoot/Consumer/Program.cs",
    "$PSScriptRoot/Consumer/TrimmedOperators.cs", "$PSScriptRoot/Consumer/TrimmedBuiltinImports.cs" -Destination $work
if ($PublishedHash) {
    $source = 'https://api.nuget.org/v3/index.json'
    "<configuration><packageSources><clear /><add key='nuget.org' value='$source' /></packageSources></configuration>" |
        Set-Content -LiteralPath "$work/NuGet.Config" -Encoding utf8NoBOM
    $expectedHash = $PublishedHash
} else {
    $package = Get-Item -LiteralPath "$Output/package/FleeNext.$Version.nupkg"
    $null = New-Item "$work/feed" -ItemType Directory
    Copy-Item -LiteralPath "$PSScriptRoot/Consumer/NuGet.Config" -Destination $work
    Copy-Item -LiteralPath $package.FullName -Destination "$work/feed"
    $expectedHash = (Get-FileHash -LiteralPath $package.FullName).Hash
}
$log = "$reports/consumer.log"
$consumerArgs = @("$work/Consumer.csproj", '-c', 'Release', "-p:ConsumerFramework=$Framework", "-p:FleeVersion=$Version",
    "-p:RestoreConfigFile=$work/NuGet.Config", "-p:RestorePackagesPath=$packages", '-p:RestoreNoHttpCache=true')
dotnet build @consumerArgs 2>&1 |
    Set-Content -LiteralPath $log
if ($LASTEXITCODE) {
    Get-Content -LiteralPath $log -Tail 30
    throw "Consumer build failed on $Framework."
}

$folder = "$packages/fleenext/$Version"
$restored = "$folder/fleenext.$Version.nupkg"
if ((Get-FileHash -LiteralPath $restored).Hash -ne $expectedHash) { throw 'Restored a different package.' }
if ($PublishedHash -and (Get-Content -LiteralPath "$folder/.nupkg.metadata" -Raw | ConvertFrom-Json).source -cne $source) {
    throw 'Expected a fresh restore from NuGet.org.'
}
$bin = "$work/bin/Release/$Framework"
$zip = [IO.Compression.ZipFile]::OpenRead($restored)
try {
    $stream = $zip.GetEntry("lib/$asset/Flee.dll").Open()
    try { $expected = Get-FileHash -InputStream $stream } finally { $stream.Dispose() }
} finally { $zip.Dispose() }
if ($expected.Hash -ne (Get-FileHash -LiteralPath "$bin/Flee.dll").Hash) { throw "Wrong DLL for $Framework." }

"Consumer $Framework using FleeNext $Version lib/$asset/Flee.dll" | Add-Content -LiteralPath $log -PassThru
if ($Framework -eq 'net48') { & "$bin/Consumer.exe" | Add-Content -LiteralPath $log -PassThru }
else { dotnet "$bin/Consumer.dll" | Add-Content -LiteralPath $log -PassThru }
if ($LASTEXITCODE) { throw "Consumer failed on $Framework." }

if (!$PublishedHash -and $Framework -eq 'net10.0') {
    & "$PSScriptRoot/Test-ConsumerDiagnostics.ps1" -Work $work -Packages $packages -Version $Version -Reports $reports
}

if (!$PublishedHash -and $IsWindows -and $Framework -eq 'net10.0') {
    $examples = "$PSScriptRoot/../docs/examples/csharp/Reference"
    Copy-Item -LiteralPath "$examples/DeploymentCheck.cs", "$examples/TrimmedRound.cs", "$examples/TrimmedMath.cs" -Destination $work

    # Keep imports and each set of DynamicDependency attributes in separate publishes.
    foreach ($check in 'TrimmedOperators', 'TrimmedBuiltinImports', 'TrimmedRound', 'TrimmedMath') {
        $trimmed = "$work/$check"
        dotnet publish @consumerArgs -r win-x64 --self-contained true -p:PublishTrimmed=true -p:TrimMode=full `
            "-p:TrimmedCheck=$check" --artifacts-path "$work/artifacts/$check" -o $trimmed 2>&1 | Add-Content -LiteralPath $log
        if ($LASTEXITCODE) {
            Get-Content -LiteralPath $log -Tail 30
            throw "$check publish failed."
        }
        if ((Get-FileHash -LiteralPath "$trimmed/Flee.dll").Hash -eq $expected.Hash) { throw "Flee.dll was not trimmed for $check." }
        & "$trimmed/$check.exe" 2>&1 | Add-Content -LiteralPath $log -PassThru
        if ($LASTEXITCODE) { throw "$check failed." }
    }

    # The exact set of methods used by the runtime varies across SDK versions.
    $withoutImports = Get-Int32StaticMethodCount "$work/TrimmedOperators"
    $withImports = Get-Int32StaticMethodCount "$work/TrimmedBuiltinImports"
    "Public static Int32 methods without imports: $withoutImports, with imports: $withImports." |
        Add-Content -LiteralPath $log -PassThru
    if ($withoutImports -ge $withImports) { throw 'Expected fewer Int32 methods without built-in imports.' }
    if ($env:GITHUB_STEP_SUMMARY) {
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "- Trimmed operator, built-in import and documentation checks passed on $Framework (win-x64)."
    }
}

if ($env:GITHUB_STEP_SUMMARY) {
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "- Passed on $Framework with FleeNext $Version using lib/$asset/Flee.dll."
}
