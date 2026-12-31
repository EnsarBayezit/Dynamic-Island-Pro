@echo off
chcp 65001 >nul
title Dynamic Island Pro - Kurulum
echo ==================================================
echo    Dynamic Island Pro v2.0 - Uygulama Kurulumu
echo ==================================================
echo.

taskkill /F /IM DynamicIslandPro.exe >nul 2>&1
taskkill /F /IM Island.exe >nul 2>&1

set "TARGET=%LOCALAPPDATA%\DynamicIsland"
if not exist "%TARGET%" mkdir "%TARGET%"

echo [1/4] Tek-dosya uygulama paketi hazirlaniyor...
dotnet publish "%~dp0Island.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o "%TARGET%" --nologo
if errorlevel 1 (
    echo.
    echo [HATA] Paketleme basarisiz oldu. .NET 10 SDK kurulu oldugundan emin olun.
    pause
    exit /b 1
)

copy /Y "%~dp0Kaldir.bat" "%TARGET%\Kaldir.bat" >nul 2>&1
copy /Y "%~dp0app.ico" "%TARGET%\app.ico" >nul 2>&1

echo [2/4] Windows baslangicina ve Uygulamalar listesine kaydediliyor...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "DynamicIsland" /f >nul 2>&1
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "DynamicIslandPro" /t REG_SZ /d "\"%TARGET%\DynamicIslandPro.exe\"" /f >nul

set "UNINST=HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DynamicIslandPro"
reg add "%UNINST%" /v "DisplayName" /t REG_SZ /d "Dynamic Island Pro" /f >nul
reg add "%UNINST%" /v "DisplayVersion" /t REG_SZ /d "2.0.0" /f >nul
reg add "%UNINST%" /v "Publisher" /t REG_SZ /d "Dynamic Island Pro" /f >nul
reg add "%UNINST%" /v "DisplayIcon" /t REG_SZ /d "%TARGET%\DynamicIslandPro.exe,0" /f >nul
reg add "%UNINST%" /v "InstallLocation" /t REG_SZ /d "%TARGET%" /f >nul
reg add "%UNINST%" /v "UninstallString" /t REG_SZ /d "cmd /c \"%TARGET%\Kaldir.bat\"" /f >nul
reg add "%UNINST%" /v "NoModify" /t REG_DWORD /d 1 /f >nul
reg add "%UNINST%" /v "NoRepair" /t REG_DWORD /d 1 /f >nul

echo [3/4] Baslat Menusu ve Masaustu kisayollari olusturuluyor...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ws = New-Object -ComObject WScript.Shell; " ^
  "$exe = '%TARGET%\DynamicIslandPro.exe'; " ^
  "$startLnk = $ws.CreateShortcut([Environment]::GetFolderPath('Programs') + '\Dynamic Island Pro.lnk'); " ^
  "$startLnk.TargetPath = $exe; $startLnk.WorkingDirectory = '%TARGET%'; $startLnk.IconLocation = $exe + ',0'; $startLnk.Description = 'Dynamic Island Pro'; $startLnk.Save(); " ^
  "$deskLnk = $ws.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\Dynamic Island Pro.lnk'); " ^
  "$deskLnk.TargetPath = $exe; $deskLnk.WorkingDirectory = '%TARGET%'; $deskLnk.IconLocation = $exe + ',0'; $deskLnk.Description = 'Dynamic Island Pro'; $deskLnk.Save();"

echo [4/4] Dynamic Island Pro baslatiliyor...
start "" "%TARGET%\DynamicIslandPro.exe"

echo.
echo ==================================================
echo   Kurulum tamamlandi!
echo   - Masaustu ve Baslat Menusune kisayol eklendi.
echo   - Sistem tepsisinden (saat yani) ve sag tikla
echo     Tema ve Ayar Studyosu'na ulasabilirsiniz.
echo ==================================================
timeout /t 4 >nul
