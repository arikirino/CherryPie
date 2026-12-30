@echo off
setlocal
cd /d "%~dp0"
dotnet build CherryPie\CherryPie.csproj -c Release
if errorlevel 1 (
    echo Build failed.
    exit /b 1
)
copy /y "CherryPie\bin\Release\CherryPie.dll" "CherryPie.dll" >nul
copy /y "CherryPie\bin\Release\CherryPie.json" "CherryPie.json" >nul
copy /y "CherryPie\bin\Release\CherryPie.deps.json" "CherryPie.deps.json" >nul
xcopy /y /i /q "CherryPie\bin\Release\Media" "Media" >nul
echo.
echo Build succeeded! Output is in:
echo   %~dp0CherryPie.dll
echo.
echo To load in FFXIV: Dalamud Settings ^> Experimental ^> Dev Plugin Locations ^> add %~dp0CherryPie.dll
endlocal
