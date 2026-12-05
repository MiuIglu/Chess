# Builds Chess.exe with the C# compiler that ships with Windows (.NET Framework 4).
# Usage:  .\build.ps1          build Chess.exe
#         .\build.ps1 -Test    build and run the tests
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "C# compiler not found: $csc" }

$root = $PSScriptRoot
$src = Join-Path $root 'src'
$exe = Join-Path $root 'Chess.exe'
$ico = Join-Path $root 'chess.ico'
$common = @('/nologo', '/optimize+', '/codepage:65001', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
$files = @(Get-ChildItem $src -Filter *.cs | ForEach-Object { $_.FullName })
# Translations (..\lang\*.txt, shared with the Linux version) are embedded in the exe
$common += @(Get-ChildItem (Join-Path (Split-Path $root -Parent) 'lang') -Filter *.txt | ForEach-Object { "/resource:$($_.FullName),Chess.lang.$($_.Name)" })

if ($Test) {
    # The test runner lives in the project root so it finds engine\stockfish.exe
    $testExe = Join-Path $root 'ChessTests.exe'
    & $csc @common /target:exe "/out:$testExe" @files (Join-Path $root 'tests\Tests.cs') /main:Chess.Tests
    if ($LASTEXITCODE -ne 0) { throw 'Compiling the tests failed' }
    & $testExe
    $code = $LASTEXITCODE
    Remove-Item $testExe
    exit $code
}

# Pass 1 without icon, then let the program draw its own icon, pass 2 with icon
& $csc @common /target:winexe "/out:$exe" @files
if ($LASTEXITCODE -ne 0) { throw 'Compiling failed' }
Start-Process -FilePath $exe -ArgumentList '--save-icon', "`"$ico`"" -Wait
& $csc @common /target:winexe "/out:$exe" "/win32icon:$ico" @files
if ($LASTEXITCODE -ne 0) { throw 'Compiling failed' }
Write-Host "Done: $exe"
