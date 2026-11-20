param(
    [string]$Apk = "$PSScriptRoot\artifacts\apk\android-arm64\com.keaiduo.mahjong-Signed.apk"
)

$ErrorActionPreference = "Stop"
$local = Get-Content -LiteralPath (Join-Path $PSScriptRoot "android-build.local.json") -Raw | ConvertFrom-Json
$tools = Join-Path $local.AndroidSdkDirectory "build-tools\37.0.0"
$env:JAVA_HOME = $local.JavaSdkDirectory
$folder = Split-Path -Parent $Apk

& (Join-Path $tools "apksigner.bat") verify --verbose $Apk

if ($LASTEXITCODE -ne 0)
{
    throw "APK signature validation failed."
}

& (Join-Path $tools "zipalign.exe") -c -P 16 4 $Apk

if ($LASTEXITCODE -ne 0)
{
    throw "APK ZIP alignment validation failed."
}

$badging = & (Join-Path $tools "aapt.exe") dump badging $Apk

if ($LASTEXITCODE -ne 0)
{
    throw "APK manifest validation failed."
}

$badging | Set-Content -LiteralPath (Join-Path $folder "manifest-badging.txt") -Encoding UTF8
$xml = & (Join-Path $tools "aapt2.exe") dump xmltree --file AndroidManifest.xml $Apk
$xml | Set-Content -LiteralPath (Join-Path $folder "manifest-tree.txt") -Encoding UTF8

if (-not ($xml -match "screenOrientation.*=(6|0x0*6)($|\s)"))
{
    throw "APK must use sensorLandscape orientation."
}

if (-not ($badging -match "sdkVersion:'24'"))
{
    throw "Unexpected minimum Android version."
}

python (Join-Path $PSScriptRoot "tools\verify_apk.py") $Apk (Join-Path $folder "verification.json")

if ($LASTEXITCODE -ne 0)
{
    throw "APK content validation failed."
}

Write-Host "PASS signature, ZIP alignment, landscape orientation and APK contents"
