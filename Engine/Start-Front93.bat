@echo off
setlocal
cd /d "%~dp0"
if exist "Engine\UnitedFront.exe" (
  "Engine\UnitedFront.exe" --front93
) else (
  dotnet run --project UnitedFront.csproj -- --front93
)
if errorlevel 1 pause
