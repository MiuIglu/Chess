# Builds the Windows release: ..\release\Chess.zip (Chess.exe, README, LICENSE and Stockfish with its license).
#   powershell -ExecutionPolicy Bypass -File windows\make-release.ps1
# First builds Chess.exe, then runs the tests (build.ps1 -Test alone does not rebuild Chess.exe).
$ErrorActionPreference = 'Stop'
$win = $PSScriptRoot
$repo = Split-Path $win -Parent
$release = Join-Path $repo 'release'
$zip = Join-Path $release 'Chess.zip'

Push-Location $win
try {
    & (Join-Path $win 'build.ps1')
    & (Join-Path $win 'build.ps1') -Test
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed - no release built.' }
} finally { Pop-Location }

# Put the files together in a temporary folder; the zip contains one folder "Chess".
$stage = Join-Path ([IO.Path]::GetTempPath()) ('chess-win-' + [Guid]::NewGuid().ToString('N'))
$dest = Join-Path $stage 'Chess'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item (Join-Path $win 'Chess.exe') $dest
Copy-Item (Join-Path $repo 'LICENSE') $dest
Copy-Item (Join-Path $repo 'README.md') $dest
$engine = Join-Path $win 'engine'
if (Test-Path (Join-Path $engine 'stockfish.exe')) {
    $e = Join-Path $dest 'engine'
    New-Item -ItemType Directory -Force $e | Out-Null
    foreach ($f in 'stockfish.exe', 'Copying.txt', 'AUTHORS', 'README.md') {
        if (Test-Path (Join-Path $engine $f)) { Copy-Item (Join-Path $engine $f) $e }
    }
    Set-Content (Join-Path $e 'STOCKFISH-SOURCE.txt') -Encoding ascii -Value @(
        'Stockfish is free software under the GNU GPL v3 (see Copying.txt).',
        'Source code: https://github.com/official-stockfish/Stockfish/tree/sf_19')
} else {
    Write-Host 'Note: no engine\stockfish.exe (run .\get-stockfish.ps1) - the release uses the built-in engine.'
}

New-Item -ItemType Directory -Force $release | Out-Null
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $dest -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host ("Done: $zip ({0} MB)" -f [Math]::Round((Get-Item $zip).Length / 1MB, 1))
