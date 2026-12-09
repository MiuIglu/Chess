# Builds release\Chess-Web.zip: the web version for offline play.
# Unzip it anywhere and double-click index.html – no server, no internet needed.
#   powershell -ExecutionPolicy Bypass -File html\make-zip.ps1
$ErrorActionPreference = 'Stop'
$html = $PSScriptRoot
$repo = Split-Path $html -Parent
$release = Join-Path $repo 'release'
$zip = Join-Path $release 'Chess-Web.zip'

# Data files (translations, openings, engine worker, font, Stockfish) are rebuilt first.
python (Join-Path $html 'tools\build_data.py')
if ($LASTEXITCODE -ne 0) { throw 'tools\build_data.py failed' }

# Only what the app needs (no tests or tools); the folder inside the zip is called "Chess-Web".
$stage = Join-Path ([IO.Path]::GetTempPath()) ('chess-web-' + [Guid]::NewGuid().ToString('N'))
$dest = Join-Path $stage 'Chess-Web'
New-Item -ItemType Directory -Force $dest | Out-Null
foreach ($item in 'index.html', 'manifest.json', 'sw.js', 'README.md', 'css', 'js', 'engine', 'fonts', 'icons') {
    Copy-Item (Join-Path $html $item) $dest -Recurse
}
New-Item -ItemType Directory -Force $release | Out-Null
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $dest -DestinationPath $zip
Remove-Item $stage -Recurse -Force
$mb = [Math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Created $zip ($mb MB)"
