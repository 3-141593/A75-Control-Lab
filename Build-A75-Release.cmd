@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build-A75-Release.ps1"
if errorlevel 1 (echo. & echo BUILD FAILED. Read the error above.)
pause
