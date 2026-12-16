@echo off
cd /d "%~dp0"
if not exist "build\Qingjian-v0.22.1.exe" powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if not exist "build\Qingjian-v0.22.1.exe" exit /b 1
start "" "%~dp0build\Qingjian-v0.22.1.exe" --data-dir "%~dp0build\trial-data"
