@echo off
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
  echo.
  echo 构建失败，请查看上方错误。
  pause
  exit /b 1
)
start "" "%~dp0bin\WallpaperManagerDesktop.exe"
