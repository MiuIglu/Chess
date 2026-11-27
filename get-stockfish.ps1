# Downloads the official Stockfish release for Windows into the "engine" folder.
# Stockfish is free software (GPLv3) by the Stockfish developers: https://stockfishchess.org
# Usage:  .\get-stockfish.ps1
param([string]$Version = 'sf_19')

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = $PSScriptRoot
$engine = Join-Path $root 'engine'
$asset = 'stockfish-windows-x86-64-universal.zip'
$url = "https://github.com/official-stockfish/Stockfish/releases/download/$Version/$asset"

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("stockfish_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
try {
    Write-Host "Downloading $url ..."
    Invoke-WebRequest $url -OutFile (Join-Path $tmp $asset)
    Expand-Archive (Join-Path $tmp $asset) (Join-Path $tmp 'x')
    $exe = Get-ChildItem (Join-Path $tmp 'x') -Recurse -Filter 'stockfish*.exe' | Select-Object -First 1
    if (-not $exe) { throw 'stockfish.exe not found in the download' }

    New-Item -ItemType Directory $engine -Force | Out-Null
    Copy-Item $exe.FullName (Join-Path $engine 'stockfish.exe') -Force
    Get-ChildItem $exe.DirectoryName -File | Where-Object { $_.Name -match '^(Copying|AUTHORS)' } |
        Copy-Item -Destination $engine -Force
    Write-Host "Stockfish installed to $engine\stockfish.exe"
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
