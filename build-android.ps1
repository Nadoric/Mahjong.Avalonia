param(
    [ValidateSet("android-arm64", "android-x64")]
    [string]$Runtime = "android-arm64",
    [string]$AndroidSdkDirectory = $env:ANDROID_HOME,
    [string]$JavaSdkDirectory = $env:JAVA_HOME
)

$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot

$localPath = Join-Path $PSScriptRoot "android-build.local.json"

if (Test-Path -LiteralPath $localPath)
{
    $local = Get-Content -LiteralPath $localPath -Raw -Encoding UTF8 | ConvertFrom-Json

    if (-not $AndroidSdkDirectory)
    {
        $AndroidSdkDirectory = $local.AndroidSdkDirectory
    }

    if (-not $JavaSdkDirectory)
    {
        $JavaSdkDirectory = $local.JavaSdkDirectory
    }
}

if (-not $AndroidSdkDirectory -or -not (Test-Path -LiteralPath $AndroidSdkDirectory))
{
    throw "Android SDK not found. Set ANDROID_HOME or pass -AndroidSdkDirectory."
}

if (-not $JavaSdkDirectory -or -not (Test-Path -LiteralPath (Join-Path $JavaSdkDirectory "bin\javac.exe")))
{
    throw "JDK 21 not found. Set JAVA_HOME or pass -JavaSdkDirectory."
}

$output = Join-Path $PSScriptRoot ("artifacts\apk\" + $Runtime)
$keys = Join-Path $PSScriptRoot "artifacts\keys"
New-Item -ItemType Directory -Path $keys -Force | Out-Null
$arguments = @(
    "publish",
    "src/Mahjong.Android/Mahjong.Android.csproj",
    "-c", "Debug",
    "-r", $Runtime,
    "--source", "https://api.nuget.org/v3/index.json",
    "-m:1",
    "-nodeReuse:false",
    "-p:EmbedAssembliesIntoApk=true",
    "-p:AndroidPackageFormats=apk",
    "-p:PublishReadyToRun=false",
    "-p:AndroidSdkDirectory=$AndroidSdkDirectory",
    "-p:JavaSdkDirectory=$JavaSdkDirectory",
    "-p:_ApkDebugKeyStore=$(Join-Path $keys 'mahjong-debug.keystore')",
    "-o", $output
)
dotnet @arguments

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

$apk = Join-Path $output "com.keaiduo.mahjong-Signed.apk"

if (-not (Test-Path -LiteralPath $apk))
{
    throw "Signed APK was not generated."
}

Write-Host "Ready: $apk"
