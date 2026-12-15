$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the official Microsoft .NET 10 SDK first.' }
dotnet test .\tests\Driver.Tests\DrunkDeer.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed. Do not run this build on a keyboard.' }
$stage = Join-Path $PSScriptRoot ('build-stage-' + [guid]::NewGuid().ToString('N'))
$build = Join-Path $PSScriptRoot 'build'
try {
    dotnet publish .\WpfApp\WpfApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -p:IncludeAllContentForSelfExtract=false -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Copy-Item LICENSE, THIRD-PARTY-NOTICES.md, ThirdPartyLicenses -Destination $stage -Recurse -Force
    if (Test-Path $build) { Remove-Item -LiteralPath $build -Recurse -Force }
    Move-Item -LiteralPath $stage -Destination $build
} finally {
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
Write-Host 'Build completed. The app has not been started. No USB communication occurred during build. Keep all files in A75Lab\build together. The .NET 10 Desktop Runtime (x64) is required.'
