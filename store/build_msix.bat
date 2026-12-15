@echo off
chcp 65001 >nul
cd /d "%~dp0\.."
title Isabelle - pakiet do Microsoft Store

rem Tworzy store\Isabelle.msix z aktualnej wersji. Wymaga .NET SDK i Windows SDK (makeappx.exe).
set "MAKEAPPX="
for /f "delims=" %%i in ('dir /b /s "%ProgramFiles(x86)%\Windows Kits\10\bin\*makeappx.exe" 2^>nul ^| findstr /i "x64"') do set "MAKEAPPX=%%i"
set "MAKEPRI="
for /f "delims=" %%i in ('dir /b /s "%ProgramFiles(x86)%\Windows Kits\10\bin\*makepri.exe" 2^>nul ^| findstr /i "x64"') do set "MAKEPRI=%%i"
if not defined MAKEAPPX (
    echo Brakuje makeappx.exe - zainstaluj Windows SDK ^(Visual Studio Installer albo developer.microsoft.com/windows/downloads/windows-sdk^)
    pause
    exit /b 1
)

echo [1/3] Buduje Isabelle...
if exist store\pkg rmdir /s /q store\pkg
dotnet publish IslandPlayer.csproj -c Release -r win-x64 --self-contained true -o store\pkg > store\msix_log.txt 2>&1
if errorlevel 1 goto :fail

echo [2/3] Ikony i manifest...
powershell -NoProfile -ExecutionPolicy Bypass -File store\make_assets.ps1 >> store\msix_log.txt 2>&1
if errorlevel 1 goto :fail
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<Version>" IslandPlayer.csproj') do set "VER=%%v"
powershell -NoProfile -Command "(Get-Content 'store\AppxManifest.xml') -replace '__VERSION__','%VER%.0' | Set-Content -Encoding UTF8 'store\pkg\AppxManifest.xml'"

rem resources.pri - bez niego Windows nie znajdzie ikon bez niebieskiego tla (altform-unplated)
if not defined MAKEPRI goto :fail
"%MAKEPRI%" createconfig /cf store\priconfig.xml /dq pl-PL_en-US /pv 10.0.0 /o >> store\msix_log.txt 2>&1
"%MAKEPRI%" new /pr store\pkg /cf store\priconfig.xml /mn store\pkg\AppxManifest.xml /of store\pkg\resources.pri /o >> store\msix_log.txt 2>&1
if errorlevel 1 goto :fail

echo [3/3] Pakuje store\Isabelle.msix...
"%MAKEAPPX%" pack /d store\pkg /p store\Isabelle.msix /o >> store\msix_log.txt 2>&1
if errorlevel 1 goto :fail

echo.
echo Gotowe: store\Isabelle.msix - wyslij go w Partner Center (Microsoft Store podpisze go sam).
explorer store
exit /b

:fail
echo Cos poszlo nie tak - szczegoly w store\msix_log.txt
pause
exit /b 1
