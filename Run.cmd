@echo off
if not exist "%~dp0A75Lab\build\A75 Control Lab.exe" (
 echo Run Build-and-Run.cmd once before launching the app.
 pause
 exit /b 1
)
start "" "%~dp0A75Lab\build\A75 Control Lab.exe"
