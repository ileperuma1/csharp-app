@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
    echo The .NET 8 SDK is not installed.
    echo Install it from https://dotnet.microsoft.com/download/dotnet/8.0  ^(choose "SDK", Windows x64^), then run this file again.
    pause
    exit /b 1
)
dotnet run -c Release
if errorlevel 1 pause
