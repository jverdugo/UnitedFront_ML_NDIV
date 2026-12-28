@echo off
setlocal
cd /d "%~dp0"
if exist "Engine\UnitedFront.exe" (
  "Engine\UnitedFront.exe" --front92
) else (
  dotnet run --project UnitedFront.csproj -- --front92
)
if errorlevel 1 pause
