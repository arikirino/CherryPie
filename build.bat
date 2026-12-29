@echo off
setlocal
cd /d "%~dp0"
dotnet build TPie\TPie.csproj -c Release
if errorlevel 1 (
    echo Build failed.
    exit /b 1
)
copy /y "TPie\bin\Release\CherryPie.dll" "CherryPie.dll" >nul
copy /y "TPie\bin\Release\CherryPie.json" "CherryPie.json" >nul
copy /y "TPie\bin\Release\CherryPie.deps.json" "CherryPie.deps.json" >nul
xcopy /y /i /q "TPie\bin\Release\Media" "Media" >nul
echo.
echo Build succeeded! Output is in:
echo   %~dp0CherryPie.dll
echo.
echo To load in FFXIV: Dalamud Settings ^> Experimental ^> Dev Plugin Locations ^> add %~dp0CherryPie.dll
endlocal
