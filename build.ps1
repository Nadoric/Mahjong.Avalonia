param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot

dotnet build tests/Mahjong.LayoutChecks/Mahjong.LayoutChecks.csproj -c $Configuration

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

dotnet run --project tests/Mahjong.Checks/Mahjong.Checks.csproj -c $Configuration

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

dotnet run --project tests/Mahjong.LayoutChecks/Mahjong.LayoutChecks.csproj -c $Configuration --no-build -- artifacts

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

dotnet publish src/Mahjong.Desktop/Mahjong.Desktop.csproj -c $Configuration -r win-x64 --self-contained false -o artifacts/win-x64

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

Write-Host "Ready: $PSScriptRoot\artifacts\win-x64\Qinghe.Mahjong.exe"
