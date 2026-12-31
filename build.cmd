@echo off
setlocal
cd /d "%~dp0"
rem Needs the .NET 10 SDK on Windows. Each build is one OpenUSBStudio.exe with everything inside.
rem   build.cmd              both builds
rem   build.cmd standalone   publish\standalone   users need nothing installed
rem   build.cmd small        publish\small        users need the .NET 10 Runtime
set "PROJECT=src\OpenUSBStudio.App"
set "COMMON=-c Release -r win-x64 -p:DebugType=none"

dotnet test OpenUSBStudio.sln -c Release || exit /b 1
if /i not "%~1"=="small" (
  dotnet publish %PROJECT% %COMMON% --self-contained true -o publish\standalone || exit /b 1
)
if /i not "%~1"=="standalone" (
  dotnet publish %PROJECT% %COMMON% --self-contained false -o publish\small || exit /b 1
)
echo.
echo Done. See the publish folder.
