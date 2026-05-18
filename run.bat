@echo off
cd /d "%~dp0"

echo ========================================
echo   AdventureGraph - AI Chat Application
echo ========================================
echo.
echo [1] Start Browser (Vite Dev Server)
echo [2] Build Desktop Executable (.exe)
echo [3] Run Built Executable (if built)
echo.

set /p mode="Select (1/2/3): "

if "%mode%"=="2" (
    start "" build-desktop.bat
) else if "%mode%"=="3" (
    start "" run-desktop.bat
) else (
    start "" run-browser.bat
)
