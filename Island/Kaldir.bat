@echo off
chcp 65001 >nul
title Dynamic Island Pro - Kaldirma
echo Dynamic Island Pro durduruluyor ve kaldiriliyor...

taskkill /F /IM DynamicIslandPro.exe >nul 2>&1
taskkill /F /IM Island.exe >nul 2>&1

reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "DynamicIslandPro" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "DynamicIsland" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DynamicIslandPro" /f >nul 2>&1

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "Remove-Item ([Environment]::GetFolderPath('Programs') + '\Dynamic Island Pro.lnk') -Force -ErrorAction SilentlyContinue; " ^
  "Remove-Item ([Environment]::GetFolderPath('Desktop') + '\Dynamic Island Pro.lnk') -Force -ErrorAction SilentlyContinue;"

set "TARGET=%LOCALAPPDATA%\DynamicIsland"
if exist "%TARGET%" (
    start "" /b cmd /c "timeout /t 1 >nul & rmdir /S /Q \"%TARGET%\""
)

echo Dynamic Island Pro basariyla kaldirildi.
timeout /t 2 >nul
