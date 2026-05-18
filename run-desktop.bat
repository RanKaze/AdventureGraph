@echo off
cd /d "%~dp0"

if exist "build\win-unpacked\AdventureGraph.exe" (
    echo Starting AdventureGraph.exe...
    start "" "build\win-unpacked\AdventureGraph.exe"
) else (
    echo Not built yet. Run build-desktop.bat first.
    pause
)
