param(
    [ValidatePattern('^[a-fA-F0-9]{40}$')][string]$SigningThumbprint,
    [string]$SignTool = 'signtool.exe',
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$exe = & (Join-Path $PSScriptRoot 'build.ps1')
if ($SigningThumbprint) {
    $tool = Get-Command $SignTool -ErrorAction Stop
    & $tool.Source sign /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $exe
    if ($LASTEXITCODE -ne 0 -or (Get-AuthenticodeSignature -LiteralPath $exe).Status -ne 'Valid') {
        throw 'The executable could not be signed with a trusted Authenticode certificate.'
    }
}

$directory = Split-Path -Parent $exe
$zip = Join-Path $directory 'ChristmasTree.zip'
$checksums = Join-Path $directory 'SHA256SUMS.txt'
Compress-Archive -LiteralPath $exe -DestinationPath $zip -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($archive.Entries.Count -ne 1 -or $archive.Entries[0].FullName -ne 'ChristmasTree.exe') {
        throw 'The ZIP must contain a single ChristmasTree.exe entry.'
    }
    $stream = $archive.Entries[0].Open()
    try {
        $exeHash = (Get-FileHash -LiteralPath $exe).Hash
        if ((Get-FileHash -InputStream $stream).Hash -ne $exeHash) {
            throw 'The archived executable differs from the standalone file.'
        }
    }
    finally { $stream.Dispose() }
}
finally { $archive.Dispose() }

$zipHash = (Get-FileHash -LiteralPath $zip).Hash
@("$($exeHash.ToLowerInvariant())  ChristmasTree.exe", "$($zipHash.ToLowerInvariant())  ChristmasTree.zip") |
    Set-Content -LiteralPath $checksums -Encoding ASCII
Get-Item -LiteralPath $exe,$zip,$checksums | Select-Object -ExpandProperty FullName
