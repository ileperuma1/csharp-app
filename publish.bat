@echo off
rem Run this on the SERVER PC (the one with the .NET 8 SDK).
rem It builds a stand-alone program into the "publish" folder. Copy that whole folder to the other PC
rem (USB stick or shared folder) and double-click TeaEstate.exe there. The other PC needs NOTHING installed.
cd /d "%~dp0"
dotnet publish TeaEstate.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
if errorlevel 1 (
    echo.
    echo Publish failed - see the messages above.
) else (
    echo.
    echo Done. Copy the whole "publish" folder to the other PC and double-click TeaEstate.exe.
)
pause
