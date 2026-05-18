@echo off
cd /d "%~dp0"

if not exist "frontend\node_modules" (
    echo Installing dependencies first...
    cd frontend
    npm install
    cd ..
)

echo ========================================
echo   Starting AdventureGraph in Browser Mode
echo ========================================
echo.

set DOTNET_PATH=C:\Program Files\dotnet\dotnet.exe

if not exist "%DOTNET_PATH%" (
    echo [WARNING] .NET SDK not found. C# backend cannot start.
    echo Please install .NET 8 SDK from: https://dotnet.microsoft.com/download
    echo.
    echo Starting frontend only...
    cd frontend
    npx vite
    cd ..
    pause
    exit /b 1
)

echo [1/2] Publishing C# backend...
cd backend
"%DOTNET_PATH%" publish src\WebApi\WebApi.csproj -c Release -o build >nul 2>&1
if %ERRORLEVEL% neq 0 (
    echo [ERROR] Backend publish failed!
    cd ..
    pause
    exit /b 1
)
echo       Backend published successfully.
cd ..

echo [2/2] Starting services...
echo Backend starting on http://localhost:19784 ...
cd backend
start "AdventureGraph Backend" "%DOTNET_PATH%" build\AdventureGraph.WebApi.dll
cd ..

echo Waiting for backend to be ready...
set /a RETRIES=0
:BACKEND_WAIT
timeout /t 2 /nobreak >nul
set /a RETRIES+=1
curl -s http://localhost:19784/api/characters >nul 2>&1
if %ERRORLEVEL% equ 0 goto BACKEND_READY
if %RETRIES% lss 15 goto BACKEND_WAIT
echo [WARNING] Backend may not have started in time, continuing anyway...

:BACKEND_READY
echo Backend is ready!

start http://localhost:5173

echo Frontend starting on http://localhost:5173 ...
cd frontend
npx vite
cd ..
pause
