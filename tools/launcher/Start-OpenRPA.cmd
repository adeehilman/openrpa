@echo off
REM Checks GitHub for a newer OpenRPA.UIKit plugin, installs it, then starts OpenRPA. No admin needed.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0OpenRPA-Launcher.ps1" %*
timeout /t 5 >nul
