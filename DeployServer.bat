@echo off
rem Double-click to upload the latest Ubuntu server build and restart the server.
rem "DeployServer.bat -DryRun" checks everything without changing the server.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\Deploy-Server.ps1" %*
set RESULT=%ERRORLEVEL%
echo.
pause
exit /b %RESULT%
