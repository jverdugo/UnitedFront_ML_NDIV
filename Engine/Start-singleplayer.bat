@echo off
setlocal
cd /d "%~dp0"
set "exe=Engine\UnitedFront.exe"
if not exist "%exe%" set "exe=UnitedFront.exe"
if exist "%exe%" (
  "%exe%" --mode singleplayer
) else (
  dotnet run --project UnitedFront.csproj -- --mode singleplayer
)
if errorlevel 1 pause
