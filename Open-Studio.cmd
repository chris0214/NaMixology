@echo off
setlocal
title Nocturne Studio
powershell.exe -NoLogo -NoProfile -File "%~dp0Open-Studio.ps1"
if errorlevel 1 (
    pause
    exit /b 1
)
