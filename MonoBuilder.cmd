@echo off
cd /d "%~dp0"
dotnet run --project "src\Engine.Runtime\Engine.Runtime.csproj" -c Debug -- %*
if errorlevel 1 pause