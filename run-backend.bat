@echo off
cd /d "%~dp0"

echo ========================================
echo   Starting AdventureGraph C# Backend
echo ========================================
echo.

set DOTNET_PATH=C:\Program Files\dotnet\dotnet.exe

if not exist "%DOTNET_PATH%" (
    echo [ERROR] .NET SDK not found at %DOTNET_PATH%
    echo Please install .NET 8 SDK from: https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

cd backend

echo [1/2] Restoring and building...
"%DOTNET_PATH%" restore src\WebApi\WebApi.csproj
if %ERRORLEVEL% neq 0 (
    echo [ERROR] Restore failed!
    pause
    exit /b 1
)

"%DOTNET_PATH%" build src\WebApi\WebApi.csproj -c Release --no-restore
if %ERRORLEVEL% neq 0 (
    echo [ERROR] Build failed!
    pause
    exit /b 1
)

echo.
echo [2/2] Starting C# backend on http://localhost:19784...
echo.
"%DOTNET_PATH%" run --project src\WebApi\WebApi.csproj --no-build -c Release
pause
