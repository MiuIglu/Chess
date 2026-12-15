# Builds the signed Android app "Chess Offline" from ../html  ->  ..\release\Chess-Android.apk
#
#   .\make-apk.ps1                      build (keystore must exist)
#   .\make-apk.ps1 -CreateKeystore      create the signing keystore once (in %APPDATA%\Chess-signing), then build
#   .\make-apk.ps1 -VersionName 1.2 -VersionCode 3
#
# Tools (portable, no admin): JDK 21, Node, Android SDK in -ToolsDir (default: %USERPROFILE%\AndroidDev).
# The keystore and its passwords are NEVER stored in the repository.
param(
    [string]$ToolsDir = "$env:USERPROFILE\AndroidDev",
    [string]$SigningDir = "$env:APPDATA\Chess-signing",
    [string]$VersionName = "1.0",
    [int]$VersionCode = 1,
    [switch]$CreateKeystore
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$repo = Split-Path $here -Parent
$html = Join-Path $repo 'html'
$release = Join-Path $repo 'release'

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE)" }
}

# ---------------------------------------------------------------- tools
$jdk = Get-ChildItem $ToolsDir -Directory -Filter 'jdk-21*' -ErrorAction SilentlyContinue | Select-Object -First 1
$node = Get-ChildItem $ToolsDir -Directory -Filter 'node-v*-win-x64' -ErrorAction SilentlyContinue | Select-Object -First 1
$sdk = Join-Path $ToolsDir 'sdk'
if (-not $jdk -or -not $node -or -not (Test-Path "$sdk\platforms")) {
    throw "Tools not found in $ToolsDir (need jdk-21*, node-v*-win-x64, sdk). See README, section 'Android app'."
}
$env:JAVA_HOME = $jdk.FullName
$env:ANDROID_HOME = $sdk
$env:ANDROID_SDK_ROOT = $sdk
$env:Path = "$($jdk.FullName)\bin;$($node.FullName);$sdk\platform-tools;$env:Path"
$buildTools = Get-ChildItem "$sdk\build-tools" -Directory | Sort-Object { [version]($_.Name -replace '-.*', '') } | Select-Object -Last 1
# Some sandboxes block Java's default temp dir for its internal loopback sockets; use a folder of our own.
New-Item -ItemType Directory -Force "$ToolsDir\tmp" | Out-Null
$env:JAVA_TOOL_OPTIONS = "-Djdk.net.unixdomain.tmpdir=$((New-Object -ComObject Scripting.FileSystemObject).GetFolder("$ToolsDir\tmp").ShortPath)"

# ---------------------------------------------------------------- keystore (outside the repo)
$props = Join-Path $SigningDir 'signing.properties'
if ($CreateKeystore) {
    if (Test-Path $props) { throw "Keystore already exists in $SigningDir - delete it first if you really want a new one (installed apps then need to be uninstalled)." }
    New-Item -ItemType Directory -Force $SigningDir | Out-Null
    $chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create(); $bytes = New-Object byte[] 32; $rng.GetBytes($bytes)
    $pw = -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
    $ks = Join-Path $SigningDir 'chess-release.jks'
    Invoke-Checked 'keytool' { keytool -genkeypair -keystore $ks -storetype PKCS12 -alias chess -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Chess Offline" -storepass $pw -keypass $pw }
    "storeFile=chess-release.jks`nstorePassword=$pw`nkeyAlias=chess`nkeyPassword=$pw`n" | Out-File $props -Encoding ascii
    Write-Host "Keystore created in $SigningDir - back up this folder! Without it, updates can't be installed over the app."
}
if (-not (Test-Path $props)) { throw "No keystore in $SigningDir. Run once: .\make-apk.ps1 -CreateKeystore" }
$env:CHESS_SIGNING_DIR = $SigningDir

Push-Location $here
try {
    # ---------------------------------------------------------------- npm packages (exact versions from package-lock.json)
    if (-not (Test-Path node_modules)) { Invoke-Checked 'npm ci' { npm ci --no-audit --no-fund } }
    $env:CI = 'true'   # no interactive prompts
    Invoke-Checked 'cap telemetry off' { npx cap telemetry off | Out-Null }   # send no usage data

    # ---------------------------------------------------------------- web assets: copy of ../html (no tests/tools, no service worker)
    if (Test-Path www) { Remove-Item www -Recurse -Force }
    New-Item -ItemType Directory www | Out-Null
    foreach ($x in 'index.html', 'manifest.json', 'css', 'engine', 'fonts', 'icons', 'js') { Copy-Item (Join-Path $html $x) www -Recurse }

    # ---------------------------------------------------------------- icon + splash sources from html/icons
    Add-Type -AssemblyName System.Drawing
    $assets = Join-Path $here 'build-assets'
    if (Test-Path $assets) { Remove-Item $assets -Recurse -Force }
    New-Item -ItemType Directory $assets | Out-Null
    function New-Png([string]$file, [int]$size, [string]$bg, [string]$src, [double]$scale) {
        $bmp = New-Object System.Drawing.Bitmap $size, $size
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        if ($bg) { $g.Clear([System.Drawing.ColorTranslator]::FromHtml($bg)) } else { $g.Clear([System.Drawing.Color]::Transparent) }
        if ($src) {
            $img = [System.Drawing.Image]::FromFile($src)
            $w = [int]($size * $scale); $o = [int](($size - $w) / 2)
            $g.DrawImage($img, $o, $o, $w, $w); $img.Dispose()
        }
        $g.Dispose(); $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    }
    $wood = '#B58863'; $dark = '#080808'
    New-Png "$assets\icon-only.png" 1024 $null "$html\icons\icon-512.png" 1.0
    New-Png "$assets\icon-foreground.png" 1024 $null "$html\icons\icon-maskable-512.png" 1.0
    New-Png "$assets\icon-background.png" 1024 $wood $null 0
    New-Png "$assets\splash.png" 2732 $dark "$html\icons\icon-512.png" 0.3
    New-Png "$assets\splash-dark.png" 2732 $dark "$html\icons\icon-512.png" 0.3
    Invoke-Checked 'capacitor-assets' { npx capacitor-assets generate --android --assetPath build-assets --androidProject native --iconBackgroundColor $wood --iconBackgroundColorDark $wood --splashBackgroundColor $dark --splashBackgroundColorDark $dark }

    # ---------------------------------------------------------------- copy web assets into the native project, build
    Invoke-Checked 'cap sync' { npx cap sync android }
    Push-Location native
    try {
        Invoke-Checked 'gradle assembleRelease' { .\gradlew.bat --no-daemon -q clean assembleRelease "-PchessVersionName=$VersionName" "-PchessVersionCode=$VersionCode" }
    } finally { Pop-Location }

    # ---------------------------------------------------------------- copy + verify
    $apk = Join-Path $here 'native\app\build\outputs\apk\release\app-release.apk'
    if (-not (Test-Path $apk)) { throw "APK not found: $apk" }
    New-Item -ItemType Directory -Force $release | Out-Null
    $out = Join-Path $release 'Chess-Android.apk'
    Copy-Item $apk $out -Force
    Invoke-Checked 'apksigner verify' { & "$($buildTools.FullName)\apksigner.bat" verify --verbose --print-certs $out | Select-String 'Verified using|Signer #1 certificate DN|SHA-256' }
    Invoke-Checked 'aapt dump' { & "$($buildTools.FullName)\aapt.exe" dump badging $out | Select-String "^package:|^application-label:|^sdkVersion|^targetSdkVersion" }
    Write-Host ("OK: {0} ({1:N1} MB)" -f $out, ((Get-Item $out).Length / 1MB))
} finally { Pop-Location }
