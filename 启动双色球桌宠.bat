@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist "dist\SsqLottoPet.exe" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "src\build.ps1"
)
start "" "dist\SsqLottoPet.exe"
