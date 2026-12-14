@echo off
if not exist "%~dp0build\A75 Control Lab.exe" (
 echo Build first using Build-and-Run.cmd.
 pause
 exit /b 1
)
start "" "%~dp0build\A75 Control Lab.exe" --a75-rgb-test
