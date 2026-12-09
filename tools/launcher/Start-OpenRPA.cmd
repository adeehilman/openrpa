@echo off
REM Robot/user: points OpenRPA at our server, opens the robot window (agent mode),
REM updates plugins first. Settings come from launcher.config.json. No admin needed.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0OpenRPA-Launcher.ps1" %*
timeout /t 5 >nul
