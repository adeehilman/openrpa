@echo off
REM Installs OpenRPA, then OpenRPA Platform, for the current user (no admin needed).
REM Silent install with your own server, for example:
REM   install.cmd /qn SERVERURL=wss://rpa.company.local/ UPDATESOURCE=\\fileserver\rpa\plugins
REM Logs: %TEMP%\OpenRPA-install.log and %TEMP%\OpenRPA-Platform-install.log
start "" /wait msiexec /i "%~dp01-OpenRPA.msi" %* /l*v "%TEMP%\OpenRPA-install.log"
if errorlevel 1 if not errorlevel 3010 (echo OpenRPA install failed, see %TEMP%\OpenRPA-install.log & exit /b 1)
start "" /wait msiexec /i "%~dp02-OpenRPA-Platform.msi" %* /l*v "%TEMP%\OpenRPA-Platform-install.log"
if errorlevel 1 if not errorlevel 3010 (echo OpenRPA Platform install failed, see %TEMP%\OpenRPA-Platform-install.log & exit /b 1)
echo Done. Open "OpenRPA Robot" from the Desktop.
