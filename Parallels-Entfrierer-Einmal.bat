@echo off
setlocal DisableDelayedExpansion
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -STA -File "%~dp0ParallelsEntfrierer.ps1" -Once
set "rc=%errorlevel%"
if /i not "%~1"=="--no-pause" pause
exit /b %rc%
