@echo off
cd /d "%~dp0"

if not exist "frontend\node_modules" (
    echo Installing dependencies first...
    cd frontend
    npm install
    cd ..
)

echo.
echo Killing any running instances...
taskkill /f /im AdventureGraph.exe 2>nul
cd frontend
echo Building desktop app...
echo Output: ..\build\win-unpacked\AdventureGraph.exe
echo.
npm run electron:build
cd ..
pause
