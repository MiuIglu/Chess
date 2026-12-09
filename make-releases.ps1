# Builds all three release files into the folder "release" (not stored in git):
#   release\Chess.zip            Windows   (windows\make-release.ps1)
#   release\Chess-linux.tar.gz   Linux     (linux\build_release.py)
#   release\Chess-Web.zip        web       (html\make-zip.ps1)
# Usage:  powershell -ExecutionPolicy Bypass -File make-releases.ps1
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot

& (Join-Path $repo 'windows\make-release.ps1')

Push-Location (Join-Path $repo 'linux')
try {
    python build_release.py --test
    if ($LASTEXITCODE -ne 0) { throw 'Linux release failed' }
} finally { Pop-Location }

& (Join-Path $repo 'html\make-zip.ps1')

Write-Host ''
Write-Host 'Release files (upload these to the GitHub release):'
Get-ChildItem (Join-Path $repo 'release') -File | ForEach-Object { Write-Host ("  {0,-22} {1,6} MB" -f $_.Name, [Math]::Round($_.Length / 1MB, 1)) }
