$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the official Microsoft .NET 10 SDK first.' }
dotnet test .\tests\Driver.Tests\DrunkDeer.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed. Do not run this build on a keyboard.' }
dotnet publish .\WpfApp\WpfApp.csproj -c Release -r win-x64 --self-contained true -o .\A75Lab\build
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host 'Build completed. The app has not been started. No USB communication occurred during build. You can launch A75 Control Lab.exe directly from A75Lab\build, or use Run-Offline.cmd for offline use.'
