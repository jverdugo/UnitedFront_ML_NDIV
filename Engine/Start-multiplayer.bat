@echo off
setlocal
cd /d "%~dp0"
set "exe=Engine\UnitedFront.exe"
if not exist "%exe%" set "exe=UnitedFront.exe"
if exist "%exe%" (
  "%exe%" --mode multiplayer
) else (
  dotnet run --project UnitedFront.csproj -- --mode multiplayer
)
if errorlevel 1 pause
