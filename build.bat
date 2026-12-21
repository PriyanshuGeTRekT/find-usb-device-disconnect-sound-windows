@echo off
setlocal
cd /d "%~dp0"
echo Building DingDetective (Release)...
dotnet build DingDetective.csproj -c Release -nologo
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)
if not exist dist mkdir dist
copy /y "bin\Release\net48\DingDetective.exe" "dist\DingDetective.exe" >nul
echo.
echo Done: dist\DingDetective.exe
endlocal
