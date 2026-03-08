@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1"
if errorlevel 1 (
  echo FastNote installation failed.
  pause
  exit /b 1
)
echo FastNote installation completed.
exit /b 0
