#Requires -Version 7.4
using namespace System.Reflection.PortableExecutable

# NuGet.org signs the submitted archive. Its content hash covers the original
# unsigned package, whereas hashing the whole download would include the signature.
function Assert-NuGetContent($Path, $ExpectedHash) {
    $log = dotnet nuget verify $Path --all --verbosity detailed --force-english-output
    if ($LASTEXITCODE -or $log -cnotcontains "Content hash: $ExpectedHash" -or
        $log -cnotcontains 'Service index: https://api.nuget.org/v3/index.json') {
        throw 'NuGet signature verification failed or the published package conflicts with this candidate.'
    }
}

function Get-SymbolRequest($Assembly) {
    $pe = [PEReader]::new($Assembly)
    try {
        $entries = $pe.ReadDebugDirectory()
        $code = $pe.ReadCodeViewDebugDirectoryData(($entries | Where-Object Type -eq CodeView))
        $checksum = $pe.ReadPdbChecksumDebugDirectoryData(($entries | Where-Object Type -eq PdbChecksum))
        $id = $code.Guid.ToString('N') + 'ffffffff'
        $name = [IO.Path]::GetFileName($code.Path.Replace('\', '/'))
        @{
            Uri = "https://symbols.nuget.org/download/symbols/$name/$id/$name"
            Headers = @{ SymbolChecksum = "SHA256:$([Convert]::ToHexString([byte[]]$checksum.Checksum))" }
        }
    } finally { $pe.Dispose() }
}

function Test-NuGetSymbols($Package, $Symbols) {
    $zip = [IO.Compression.ZipFile]::OpenRead($Package)
    $symbolsZip = [IO.Compression.ZipFile]::OpenRead($Symbols)
    try {
        $assemblies = @($zip.Entries | Where-Object FullName -like 'lib/*/Flee.dll')
        if (!$assemblies) { throw 'No Flee assemblies to verify.' }
        $complete = $true
        foreach ($dll in $assemblies) {
            $inputStream = $dll.Open()
            $copy = [IO.MemoryStream]::new()
            try { $inputStream.CopyTo($copy) } finally { $inputStream.Dispose() }
            $copy.Position = 0
            $request = Get-SymbolRequest $copy
            $response = Invoke-WebRequest @request -SkipHttpErrorCheck -TimeoutSec 30
            if ($response.StatusCode -eq 404) {
                Write-Host "Pending symbols for $($dll.FullName)."
                $complete = $false
                continue
            }
            if ($response.StatusCode -ne 200) { throw "Symbol server returned $($response.StatusCode)." }
            $stream = $symbolsZip.GetEntry([IO.Path]::ChangeExtension($dll.FullName, 'pdb')).Open()
            try { $expected = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ((Get-FileHash -InputStream $response.RawContentStream).Hash -ne $expected) {
                throw "Conflicting symbols for $($dll.FullName)."
            }
        }
        return $complete
    } finally {
        $zip.Dispose()
        $symbolsZip.Dispose()
    }
}

# A 404 cannot distinguish an interrupted upload from pending validation.
function Get-NuGetUploadState($Version, $Package, $Symbols, $DownloadDirectory = $env:RUNNER_TEMP) {
    $lowerVersion = $Version.ToLowerInvariant()
    $url = "https://api.nuget.org/v3-flatcontainer/fleenext/$lowerVersion/fleenext.$lowerVersion.nupkg"
    $download = Join-Path $DownloadDirectory "fleenext.$Version.nupkg"
    $response = Invoke-WebRequest $url -OutFile $download -PassThru -SkipHttpErrorCheck -TimeoutSec 30
    if ($response.StatusCode -eq 404) { return 'Missing' }
    if ($response.StatusCode -ne 200) { throw "NuGet returned $($response.StatusCode)." }

    $hash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($Package)))
    Assert-NuGetContent $download $hash
    $archive = Invoke-WebRequest "https://www.nuget.org/api/v2/symbolpackage/FleeNext/$lowerVersion" -SkipHttpErrorCheck -TimeoutSec 30
    if ($archive.StatusCode -eq 404) { return 'PackageOnly' }
    if ($archive.StatusCode -ne 200) { throw "Symbol package download returned $($archive.StatusCode)." }
    if ((Get-FileHash -InputStream $archive.RawContentStream).Hash -ne (Get-FileHash -LiteralPath $Symbols).Hash) {
        throw 'Conflicting symbol package.'
    }
    return 'Uploaded'
}

function Get-NuGetState($Version, $Package, $Symbols, $DownloadDirectory = $env:RUNNER_TEMP) {
    $state = Get-NuGetUploadState $Version $Package $Symbols $DownloadDirectory
    if ($state -ne 'Uploaded') { return $state }
    $lowerVersion = $Version.ToLowerInvariant()
    $listing = Invoke-WebRequest "https://api.nuget.org/v3/registration5-gz-semver2/fleenext/$lowerVersion.json" -SkipHttpErrorCheck -TimeoutSec 30
    if ($listing.StatusCode -eq 404) { return 'Indexing' }
    if ($listing.StatusCode -ne 200 -or ($listing.Content | ConvertFrom-Json).listed -ne $true) {
        throw 'Package listing is unavailable or unlisted.'
    }
    if (!(Test-NuGetSymbols $Package $Symbols)) { return 'SymbolsMissing' }
    return 'Ready'
}
