# Windows PowerShell 5.1 or PowerShell 7. No GitHub upload is performed.
[CmdletBinding()]
param([string[]]$AdditionalDriverNames = @())
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repo = 'E:\Git\A75-Control-Lab'
$release = 'E:\Git\A75-Release-Final'
$backup = 'E:\Git\A75-Release-Final-backup'
$parent = 'E:\Git'
$token = [Guid]::NewGuid().ToString('N')
$stage = Join-Path $parent ('.A75-release-stage-' + $token)
$tempZip = Join-Path $parent ('.A75-release-' + $token + '.zip')
$tempHash = Join-Path $parent ('.A75-release-' + $token + '.sha256')
$lockStream = $null
$locationPushed = $false

function Assert-NoReparsePoints([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $pending = New-Object 'System.Collections.Generic.Stack[string]'
    $pending.Push($Path)
    while ($pending.Count -gt 0) {
        $item = Get-Item -LiteralPath $pending.Pop() -Force
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Refusing to modify a junction/symlink: $($item.FullName)"
        }
        if ($item.PSIsContainer) {
            foreach ($child in @(Get-ChildItem -LiteralPath $item.FullName -Force)) { $pending.Push($child.FullName) }
        }
    }
}
function Remove-ReleaseDirectory([string]$Path) {
    $full = [IO.Path]::GetFullPath($Path).TrimEnd('\','/')
    if ($full -notin @($release, $backup, $stage)) { throw "Unexpected deletion path: $full" }
    Assert-NoReparsePoints $full
    if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }
}
function Get-ReleaseLabel([string]$Version) {
    if ($Version -match '^(\d+\.\d+)\.0-rc\.(\d+(?:\.\d+)*)$') { return "v$($Matches[1])-RC$($Matches[2])" }
    if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[A-Za-z0-9.-]+)?$') { throw "Unsupported project version: $Version" }
    return 'v' + $Version
}
function Copy-LicenseFile([string]$Source, [string]$Destination) {
    $copy = -not (Test-Path -LiteralPath $Destination -PathType Leaf)
    if (-not $copy) { $copy = (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $Destination -Algorithm SHA256).Hash }
    if ($copy) {
        $null = New-Item -ItemType Directory -Path (Split-Path -Parent $Destination) -Force
        Copy-Item -LiteralPath $Source -Destination $Destination -Force
    }
}
function Copy-ReleaseLicenses([string]$SourceRoot, [string]$TargetRoot) {
    foreach ($name in @('LICENSE','THIRD-PARTY-NOTICES.md')) { Copy-LicenseFile (Join-Path $SourceRoot $name) (Join-Path $TargetRoot $name) }
    $sourceFolder = Join-Path $SourceRoot 'ThirdPartyLicenses'
    foreach ($file in @(Get-ChildItem -LiteralPath $sourceFolder -File -Recurse)) {
        $relative = $file.FullName.Substring($sourceFolder.Length).TrimStart('\','/')
        Copy-LicenseFile $file.FullName (Join-Path (Join-Path $TargetRoot 'ThirdPartyLicenses') $relative)
    }
}
function Get-DriverProcesses {
    $names = @('A75 Control Lab','DrunkDeer-Control','DrunkDeer Control','DrunkDeer') + $AdditionalDriverNames
    foreach ($process in @(Get-Process)) {
        if ($process.Id -eq $PID) { continue }
        $match = $names -contains $process.ProcessName
        try {
            $path = $process.Path
            if ($path) {
                foreach ($root in @($release,$backup)) { if ($path.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) { $match = $true } }
                $product = [Diagnostics.FileVersionInfo]::GetVersionInfo($path).ProductName
                if ($product -and $product -match '(?i)^(DrunkDeer(?:[- ]Control)?|A75 Control Lab)$') { $match = $true }
            }
        } catch { } # Known process names are still checked if metadata is inaccessible.
        if ($match) { $process }
    }
}
function Stop-DriverProcesses {
    $drivers = @(Get-DriverProcesses)
    if ($drivers.Count -eq 0) { return }
    Write-Host 'Closing drivers. Unsaved edits in processes that need forced termination may be lost.' -ForegroundColor Yellow
    foreach ($driver in $drivers) { Write-Host ("  {0} (PID {1})" -f $driver.ProcessName,$driver.Id) }
    if (-not ('A75ReleaseNative' -as [type])) {
        Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class A75ReleaseNative {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
}
'@
    }
    $message = [A75ReleaseNative]::RegisterWindowMessage('A75ControlLab_ShutdownRequest_v1')
    if ($message -ne 0) { $null = [A75ReleaseNative]::PostMessage([IntPtr]0xffff,$message,[IntPtr]::Zero,[IntPtr]::Zero) }
    foreach ($driver in $drivers) { try { $null = $driver.CloseMainWindow() } catch { } }
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        $remaining = @(Get-DriverProcesses)
        if ($remaining.Count -eq 0) { return }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $deadline)
    foreach ($driver in $remaining) { Stop-Process -Id $driver.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 500
    if (@(Get-DriverProcesses).Count -gt 0) { throw 'A driver could not be stopped. Exit it manually (or run this script with matching permissions) and retry.' }
}
function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE. Existing release and backup were not rotated." }
}

try {
    if ($env:OS -ne 'Windows_NT') { throw 'Run this script on your Windows PC.' }
    $null = Get-Command dotnet -ErrorAction Stop
    foreach ($path in @($repo,$parent)) { if (-not (Test-Path -LiteralPath $path -PathType Container)) { throw "Folder missing: $path" } }
    $lockStream = [IO.File]::Open((Join-Path $parent '.A75-release.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    foreach ($path in @($release,$backup)) { Assert-NoReparsePoints $path }
    foreach ($name in @('WpfApp\WpfApp.csproj','tests\Driver.Tests\DrunkDeer.Tests.csproj','LICENSE','THIRD-PARTY-NOTICES.md','ThirdPartyLicenses')) {
        if (-not (Test-Path -LiteralPath (Join-Path $repo $name))) { throw "Required project file/folder missing: $name" }
    }
    [xml]$project = Get-Content -LiteralPath (Join-Path $repo 'WpfApp\WpfApp.csproj') -Raw
    $versionNodes = @($project.SelectNodes('/Project/PropertyGroup/Version'))
    if ($versionNodes.Count -ne 1) { throw 'Expected one explicit <Version> in WpfApp.csproj.' }
    $version = $versionNodes[0].InnerText.Trim()
    $label = Get-ReleaseLabel $version
    $zip = Join-Path $parent ("A75-Control-Lab-$label-Windows-x64.zip")
    $checksum = Join-Path $parent 'SHA256.txt'
    Write-Host "Building $version" -ForegroundColor Cyan
    Stop-DriverProcesses
    Push-Location $repo; $locationPushed = $true
    Invoke-Dotnet -Arguments @('test','.\tests\Driver.Tests\DrunkDeer.Tests.csproj','-c','Release')
    Invoke-Dotnet -Arguments @('publish','.\WpfApp\WpfApp.csproj','-c','Release','-r','win-x64','--self-contained','false','-p:PublishSingleFile=false','-p:IncludeAllContentForSelfExtract=false','-o',$stage)
    if (-not (Test-Path -LiteralPath (Join-Path $stage 'A75 Control Lab.exe') -PathType Leaf)) { throw 'Published executable is missing.' }
    Copy-ReleaseLicenses $repo $stage
    Write-Host 'Creating ZIP and checksum...'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$tempZip,[IO.Compression.CompressionLevel]::Optimal,$false)
    $archive = [IO.Compression.ZipFile]::OpenRead($tempZip)
    try {
        if ($archive.Entries.FullName -notcontains 'A75 Control Lab.exe' -or $archive.Entries.FullName -notcontains 'LICENSE') { throw 'ZIP validation failed.' }
    } finally { $archive.Dispose() }
    $hash = (Get-FileHash -LiteralPath $tempZip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($tempHash,($hash + ' *' + [IO.Path]::GetFileName($zip) + "`r`n"),[Text.Encoding]::ASCII)
    # Only rotate after tests, publish, licensing and packaging all succeed.
    Stop-DriverProcesses # Catch a driver reopened during the build.
    $hadCurrentRelease = Test-Path -LiteralPath $release
    if ($hadCurrentRelease) {
        Remove-ReleaseDirectory $backup
        Move-Item -LiteralPath $release -Destination $backup
    }
    try { Move-Item -LiteralPath $stage -Destination $release }
    catch {
        if (-not (Test-Path -LiteralPath $release) -and (Test-Path -LiteralPath $backup)) { Move-Item -LiteralPath $backup -Destination $release }
        throw
    }
    if (-not $hadCurrentRelease) { Remove-ReleaseDirectory $backup }
    Move-Item -LiteralPath $tempZip -Destination $zip -Force
    Move-Item -LiteralPath $tempHash -Destination $checksum -Force
    Write-Host "`nRelease ready: $release" -ForegroundColor Green
    Write-Host "Backup:        $backup"
    Write-Host "Upload ZIP:    $zip"
    Write-Host "Checksum:      $checksum"
    Write-Host 'No Git commit, push, GitHub release, or application launch was performed.'
} catch {
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally {
    if ($locationPushed) { Pop-Location }
    if (Test-Path -LiteralPath $stage) { Remove-ReleaseDirectory $stage }
    foreach ($path in @($tempZip,$tempHash)) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force } }
    if ($null -ne $lockStream) { $lockStream.Dispose() }
}
