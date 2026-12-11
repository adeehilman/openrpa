@echo off
REM Developer: same server and plugin update as Start-OpenRPA.cmd, but opens the designer.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0OpenRPA-Launcher.ps1" -Mode designer -ShortcutName "OpenRPA Designer" -ShortcutCmd "Start-OpenRPA-Designer.cmd" %*
timeout /t 5 >nul
