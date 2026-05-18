@echo off
cd /d "%~dp0"

if not exist "frontend\node_modules" (
    echo Installing dependencies first...
    cd frontend
    npm install
    cd ..
)

echo Building AdventureGraph...
cd frontend
call npm run electron:build
if %errorlevel% neq 0 (
    echo Build failed!
    pause
    exit /b %errorlevel%
)
cd ..

echo Starting AdventureGraph...
start "" "build\win-unpacked\AdventureGraph.exe"
