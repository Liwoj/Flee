# Hash and decode the same bytes at selection and again after artifact download.
function Read-StableNotesText([byte[]]$Bytes) {
    $notes = [Text.UTF8Encoding]::new($false, $true).GetString($Bytes)
    if ([string]::IsNullOrWhiteSpace($notes) -or $notes[0] -eq [char]0xfeff -or $notes.Contains([char]0)) {
        throw 'Expected nonempty UTF-8 Markdown without BOM or NUL in stable release notes.'
    }
    [pscustomobject]@{
        Notes = $notes
        Sha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes)).ToLowerInvariant()
    }
}
