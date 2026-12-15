#requires -Version 7.0
[CmdletBinding()]
param([string] $Tag)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location (Join-Path $PSScriptRoot '..')
$stage = $null
try {
    $notes = Get-Content RELEASE_NOTES.md -Raw -Encoding utf8
    if ($notes -cnotmatch '\A# G300 Studio (v(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2})\r?\n') {
        throw 'Expected a vMAJOR.MINOR.PATCH heading in RELEASE_NOTES.md.'
    }
    $version = $Matches[1]
    if ($PSBoundParameters.ContainsKey('Tag') -and $Tag -cne $version) {
        throw "The tag must match $version in RELEASE_NOTES.md."
    }

    $asset = "G300Studio-$version-win64.zip"
    foreach ($path in 'README.md', 'README.zh-CN.md', 'RELEASE_NOTES.md') {
        if (!(Get-Content $path -Raw -Encoding utf8).Contains($asset)) {
            throw "Update the archive name in $path to $asset."
        }
    }

    & .\Build.cmd test
    if ($LASTEXITCODE -ne 0) { throw 'Build or tests failed.' }

    # Only these three files may come from a local installation.
    $files = [ordered]@{
        'G300.exe' = 'dist/G300.exe'
        'G300.Link.exe' = 'dist/G300.Link.exe'
        'Runtime/G300.Console.exe' = 'dist/Runtime/G300.Console.exe'
    }
    foreach ($path in @(
        'LICENSE', 'THIRD_PARTY_NOTICES.md', 'RELEASE_NOTES.md',
        'docs/runtime.md', 'docs/guide.md', 'src/Bridge/go.mod', 'src/Bridge/go.sum',
        'licenses/go.txt', 'licenses/netstack-0.9.0.txt', 'licenses/btree-1.1.2.txt',
        'licenses/x-sys-0.19.0.txt', 'licenses/x-time-0.5.0.txt'
    )) {
        $files[$path] = $path
    }

    $output = New-Item -ItemType Directory -Path "artifacts/$version" -Force
    $stage = New-Item -ItemType Directory -Path (Join-Path $output.FullName ([guid]::NewGuid()))
    $zipPath = Join-Path $stage.FullName $asset
    $zip = [IO.Compression.ZipFile]::Open($zipPath, 'Create')
    try {
        foreach ($entry in $files.GetEnumerator()) {
            $source = Get-Item -LiteralPath $entry.Value
            if (!$source.Length -or $source.LinkType) { throw "Invalid input $($entry.Value)" }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $source.FullName, $entry.Key)
        }
    } finally {
        $zip.Dispose()
    }

    $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        if ($zip.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP size.' }
        foreach ($name in $files.Keys) {
            $stream = $zip.GetEntry($name).Open()
            try {
                $actual = (Get-FileHash -InputStream $stream).Hash
                if ($actual -ne (Get-FileHash -LiteralPath $files[$name]).Hash) {
                    throw "ZIP entry failed verification: $name"
                }
            } finally {
                $stream.Dispose()
            }
        }
    } finally {
        $zip.Dispose()
    }

    $checksum = (Get-FileHash $zipPath).Hash.ToLowerInvariant() + '  ' + $asset
    Set-Content (Join-Path $stage.FullName 'checksums.txt') $checksum -Encoding ascii
    $body = @"
$($notes.TrimEnd())

## SHA-256

    $checksum
"@
    Set-Content (Join-Path $stage.FullName 'release.md') $body -Encoding utf8NoBOM
    foreach ($file in $asset, 'checksums.txt', 'release.md') {
        Move-Item -LiteralPath (Join-Path $stage.FullName $file) -Destination $output.FullName -Force
    }
    Write-Host "Verified $($files.Count) files in $($output.FullName)"
    Write-Host $checksum
} finally {
    Pop-Location
    if ($stage) {
        foreach ($file in $asset, 'checksums.txt', 'release.md') {
            $tempFile = Join-Path $stage.FullName $file
            if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile }
        }
        Remove-Item -LiteralPath $stage.FullName
    }
}
