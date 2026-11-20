@echo off
setlocal
cd /d "%~dp0"
if exist "artifacts\win-x64\Qinghe.Mahjong.exe" (
    start "" "artifacts\win-x64\Qinghe.Mahjong.exe"
    exit /b 0
)
dotnet run --project "src\Mahjong.Desktop\Mahjong.Desktop.csproj" -c Release
if errorlevel 1 pause
