@echo off
setlocal
cd /d "%~dp0"
echo Close all other A75 Lab instances and original DrunkDeer software first.
echo Building and running tests. No keyboard communication during build.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build.ps1"
if errorlevel 1 (
  echo Build or tests failed. No application launched.
  pause
  exit /b 1
)
if not exist "%~dp0build\A75 Control Lab.exe" (
  echo Executable missing. No application launched.
  pause
  exit /b 1
)
call "%~dp0Run-Hardware-Test.cmd"
