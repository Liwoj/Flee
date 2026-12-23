#Requires -Version 7.0
using namespace System.Reflection.Metadata
using namespace System.Reflection.PortableExecutable

param(
    [Parameter(Mandatory)][string]$Symbols,
    [Parameter(Mandatory)][IO.Compression.ZipArchive]$Package,
    [Parameter(Mandatory)][string[]]$Frameworks,
    [Parameter(Mandatory)][string[]]$Sources,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Revision
)

$ErrorActionPreference = 'Stop'

function Open-Entry($archive, $name) {
    $entry = $archive.GetEntry($name)
    if (!$entry.Length) { throw "Missing $name" }
    $stream = $entry.Open()
    $copy = [IO.MemoryStream]::new()
    try { $stream.CopyTo($copy) } finally { $stream.Dispose() }
    $copy.Position = 0
    return $copy
}

function Assert-Symbols($framework) {
    $pe = [PEReader]::new((Open-Entry $Package "lib/$framework/Flee.dll"))
    $stream = Open-Entry $zip "lib/$framework/Flee.pdb"
    try {
        $pdb = [MetadataReaderProvider]::FromPortablePdbStream($stream)
        $reader = $pdb.GetMetadataReader()
        $id = [BlobContentId]::new($reader.DebugMetadataHeader.Id)
        $entries = $pe.ReadDebugDirectory()
        $entry = $entries | Where-Object Type -eq CodeView
        $code = $pe.ReadCodeViewDebugDirectoryData($entry)
        if ($code.Guid -ne $id.Guid -or $entry.Stamp -ne $id.Stamp) {
            throw "PDB does not match the $framework DLL."
        }

        # Portable PDB checksums cover the file with the 20-byte content ID zeroed.
        $checksum = $pe.ReadPdbChecksumDebugDirectoryData(($entries | Where-Object Type -eq PdbChecksum))
        $bytes = $stream.ToArray()
        [Array]::Clear($bytes, $reader.DebugMetadataHeader.IdStartOffset, 20)
        $hash = (Get-FileHash -InputStream ([IO.MemoryStream]::new($bytes))).Hash
        if ($checksum.AlgorithmName -ne 'SHA256' -or $hash -ne [BitConverter]::ToString($checksum.Checksum).Replace('-', '')) {
            throw "PDB checksum mismatch for $framework."
        }

        $maps = foreach ($handle in $reader.CustomDebugInformation) {
            $info = $reader.GetCustomDebugInformation($handle)
            if ($reader.GetGuid($info.Kind) -eq 'CC110556-A091-4D38-9FEC-25AB9A351A6A') {
                [Text.Encoding]::UTF8.GetString($reader.GetBlobBytes($info.Value)) | ConvertFrom-Json
            }
        }
        $url = "https://raw.githubusercontent.com/Liwoj/Flee/$Revision/*"
        if (@($maps).Count -ne 1 -or $maps.documents.'/_/*' -cne $url -or
            @($maps.documents.PSObject.Properties).Count -ne 1) {
            throw "Unexpected Source Link mapping for $framework."
        }

        $seen = @{}
        foreach ($handle in $reader.Documents) {
            $document = $reader.GetDocument($handle)
            $name = $reader.GetString($document.Name)
            if ($name.StartsWith("/_/src/Flee/obj/Release/$framework/")) { continue }
            $hash = [BitConverter]::ToString($reader.GetBlobBytes($document.Hash)).Replace('-', '')
            if (!$expected.ContainsKey($name) -or $expected[$name] -ne $hash) {
                throw "Source Link document differs from packaged source at $name ($framework)."
            }
            $seen[$name] = $true
        }
        if ($seen.Count -ne $expected.Count) { throw "Incomplete Source Link documents for $framework." }
    } finally {
        if ($pdb) { $pdb.Dispose() }
        $stream.Dispose()
        $pe.Dispose()
    }
}

$zip = [IO.Compression.ZipFile]::OpenRead($Symbols)
try {
    $reader = [IO.StreamReader]::new((Open-Entry $zip 'Flee.Next.nuspec'))
    try { $meta = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
    if ($meta.id -cne 'Flee.Next' -or $meta.version -cne $Version -or
        $meta.packageTypes.packageType.name -cne 'SymbolsPackage' -or
        $meta.repository.url -cne 'https://github.com/Liwoj/Flee' -or $meta.repository.commit -cne $Revision) {
        throw 'Unexpected symbol package identity, type or revision.'
    }
    if (@($zip.Entries | Where-Object FullName -like 'lib/*').Count -ne $Frameworks.Count) {
        throw 'Unexpected symbol package assets.'
    }
    $expected = [hashtable]::new([StringComparer]::Ordinal)
    foreach ($file in $Sources -clike '*.cs') {
        $stream = $Package.GetEntry("source/$file").Open()
        try { $expected["/_/$file"] = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
    }
    foreach ($framework in $Frameworks) { Assert-Symbols $framework }
    "Verified $($Frameworks.Count) portable PDBs and Source Link for $($expected.Count) source files at $Revision."
} finally {
    $zip.Dispose()
}
