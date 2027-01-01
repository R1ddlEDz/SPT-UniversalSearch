@echo off
setlocal
set "SPTDIR=C:\SPT5"
set /p "SPTDIR=SPT game directory [C:\SPT5]: "
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build-and-Install.ps1" -GamePath "%SPTDIR%"
if errorlevel 1 (
  echo Setup failed. No plugin should be installed if the tests or build failed.
) else (
  echo Setup finished.
)
pause
