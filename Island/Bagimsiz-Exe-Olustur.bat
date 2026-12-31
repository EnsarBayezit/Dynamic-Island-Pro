@echo off
chcp 65001 >nul
title Dynamic Island Pro - Tam Bagimsiz EXE Olusturucu
echo ============================================================
echo   Dynamic Island Pro - Tam Bagimsiz (Portable) EXE Olustur
echo   (Baska Windows PC'lerde .NET kurulu olmadan calisir)
echo ============================================================
echo.

set "OUT=%~dp0..\App-Portable"
if not exist "%OUT%" mkdir "%OUT%"

echo Derleniyor ve paketleniyor (ilk seferde .NET runtime indirilebilir)...
dotnet publish "%~dp0Island.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o "%OUT%" --nologo
if errorlevel 1 (
    echo.
    echo [HATA] Olusturma basarisiz oldu. Internet baglantisi ve .NET 10 SDK gereklidir.
    pause
    exit /b 1
)

echo.
echo Hazir! Tek dosya uygulamaniz:
echo   %OUT%\DynamicIslandPro.exe
echo.
explorer "%OUT%"
pause
