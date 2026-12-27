@echo off
rem Needs the .NET 10 SDK on Windows.
dotnet test "%~dp0OpenUSBStudio.sln" -c Release || exit /b 1
dotnet publish "%~dp0src\OpenUSBStudio.App\OpenUSBStudio.App.csproj" -c Release -o "%~dp0publish"
