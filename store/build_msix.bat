@echo off
chcp 65001 >nul
cd /d "%~dp0\.."
title Isabelle - pakiet do Microsoft Store

rem Tworzy store\Isabelle.msix z aktualnej wersji. Wymaga .NET SDK i Windows SDK (makeappx.exe).
set "MAKEAPPX="
for /f "delims=" %%i in ('dir /b /s "%ProgramFiles(x86)%\Windows Kits\10\bin\*makeappx.exe" 2^>nul ^| findstr /i "x64"') do set "MAKEAPPX=%%i"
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
mkdir store\pkg\Assets 2>nul
powershell -NoProfile -ExecutionPolicy Bypass -Command "Add-Type -AssemblyName System.Drawing; $src=[Drawing.Image]::FromFile((Resolve-Path 'assets\logo.png')); foreach($s in @(@('Square44x44Logo',44,44),@('Square150x150Logo',150,150),@('Wide310x150Logo',310,150),@('StoreLogo',50,50))){ $b=New-Object Drawing.Bitmap($s[1],$s[2]); $g=[Drawing.Graphics]::FromImage($b); $g.InterpolationMode='HighQualityBicubic'; $side=[Math]::Min($s[1],$s[2]); $g.DrawImage($src,($s[1]-$side)/2,($s[2]-$side)/2,$side,$side); $b.Save('store\pkg\Assets\'+$s[0]+'.png'); $g.Dispose(); $b.Dispose() }" >> store\msix_log.txt 2>&1
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<Version>" IslandPlayer.csproj') do set "VER=%%v"
powershell -NoProfile -Command "(Get-Content 'store\AppxManifest.xml') -replace '__VERSION__','%VER%.0' | Set-Content -Encoding UTF8 'store\pkg\AppxManifest.xml'"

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
