@echo off
echo Killing backend processes...
taskkill /f /im WebApi.exe 2>nul
timeout /t 2 /nobreak >nul

set "DB=%APPDATA%\AdventureGraph\adventuregraph.db"
if exist "%DB%" (
    del /f "%DB%"
    echo Deleted: %DB%
) else (
    echo Not found: %DB%
)

echo.
echo Done. Restart the backend (dotnet run) and recreate characters.
pause
