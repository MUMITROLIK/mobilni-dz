@echo off
cd /d "%~dp0"
dotnet run --project App\BoxFinder.csproj -p:Desktop=true
if errorlevel 1 pause
