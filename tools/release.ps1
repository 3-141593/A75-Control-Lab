#Requires -Version 5.1
<#
.SYNOPSIS
  Builds a framework-dependent Windows x64 release ZIP and SHA256.txt.
.DESCRIPTION
  Runs tests, publishes to a new staging folder, copies all license notices,
  and packages the entire output. Never commits, tags, pushes or uploads.
  Requires the .NET 10 SDK. The resulting app requires .NET 10 Desktop Runtime.
.EXAMPLE
  powershell -File tools/release.ps1 -Version 1.0.0-rc.9.2 -SkipBump
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$')]
    [string]$Version,
    [switch]$SkipBump,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$csproj = Join-Path $repo 'WpfApp/WpfApp.csproj'
$tag = "v$Version"
$dist = Join-Path $repo "dist/$tag"
if (Test-Path $dist) { throw "Release output already exists: $dist. Move it aside before rebuilding." }
$current = ([xml](Get-Content $csproj -Raw)).SelectSingleNode("/Project/PropertyGroup/Version").InnerText
if ($SkipBump -and $current -ne $Version) { throw "Project version is $current, not $Version." }
if (-not $SkipBump -and $current -ne $Version) {
    $text = [IO.File]::ReadAllText($csproj)
    $numeric = ($Version -split '-')[0] + '.0'
    $text = [regex]::Replace($text, '<Version>[^<]+</Version>', "<Version>$Version</Version>")
    $text = [regex]::Replace($text, '<FileVersion>[^<]+</FileVersion>', "<FileVersion>$numeric</FileVersion>")
    $text = [regex]::Replace($text, '<AssemblyVersion>[^<]+</AssemblyVersion>', "<AssemblyVersion>$numeric</AssemblyVersion>")
    [IO.File]::WriteAllText($csproj, $text)
}
if (-not $SkipTests) {
    dotnet test (Join-Path $repo 'tests/Driver.Tests/DrunkDeer.Tests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; not publishing.' }
}
$stage = Join-Path ([IO.Path]::GetTempPath()) ('A75-release-' + [guid]::NewGuid().ToString('N'))
# Match the existing RC naming convention, including RC9.2.
$label = $Version -replace '^1\.0\.0-rc\.', '1.0-RC'
$assetName = "A75-Control-Lab-v$label-Windows-x64.zip"
try {
    dotnet publish $csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -p:IncludeAllContentForSelfExtract=false -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    foreach ($name in @('A75 Control Lab.exe','A75 Control Lab.dll','A75 Control Lab.runtimeconfig.json')) {
        if (-not (Test-Path (Join-Path $stage $name))) { throw "Missing published file: $name" }
    }
    foreach ($name in @('LICENSE','THIRD-PARTY-NOTICES.md','ThirdPartyLicenses')) {
        Copy-Item -LiteralPath (Join-Path $repo $name) -Destination $stage -Recurse -Force
    }
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    $asset = Join-Path $dist $assetName
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $asset
    $hash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $dist 'SHA256.txt'), "$hash  $assetName`n")
    Write-Host "Ready: $asset"
    Write-Host "Checksum: $(Join-Path $dist 'SHA256.txt')"
    Write-Host "Test the extracted ZIP on Windows before committing, tagging or publishing $tag."
} finally {
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
