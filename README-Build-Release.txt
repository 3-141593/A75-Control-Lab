A75 release automation

Put Build-A75-Release.ps1 and Build-A75-Release.cmd together in:
E:\Git\A75-Control-Lab
Double-click Build-A75-Release.cmd. Save your driver edits first.

Paths:
  Source:  E:\Git\A75-Control-Lab
  Release: E:\Git\A75-Release-Final
  Backup:  E:\Git\A75-Release-Final-backup

The script attempts graceful driver shutdown, then force-stops recognized
leftovers after ten seconds. An elevated driver may require matching permissions.
It runs tests, publishes a framework-dependent Windows x64 build into staging,
adds license/attribution files if absent or different, and builds a ZIP/checksum.
After those steps succeed, the old backup is removed and the current release
becomes the new backup. Failed builds leave the existing release/backup alone.
There is one backup, not a growing history of backups.

ZIP naming comes from WpfApp\WpfApp.csproj's Version. For example,
1.0.0-rc.9.4 produces E:\Git\A75-Control-Lab-v1.0-RC9.4-Windows-x64.zip.
The matching checksum is E:\Git\SHA256.txt.
Update Version before running when preparing a new release.
Running the same version again replaces that version's ZIP and checksum.

The script does not commit/push code, upload to GitHub, change your settings,
copy personal profiles/macros, or relaunch a driver. Here 'publish' means dotnet
publish (building the distributable), not creating a public GitHub release.

Recognized driver names: A75 Control Lab, DrunkDeer-Control, DrunkDeer Control,
and DrunkDeer, plus exact DrunkDeer/A75 product metadata. Processes running
from the release/backup folders are also stopped. For a differently named
custom driver, run the PowerShell file with -AdditionalDriverNames 'ProcessName'
(without .exe). Avoid renaming drivers just for this script.

License notices are texts accompanying the bundled third-party components.
You do not need to gather them again: this script packages the existing
LICENSE, THIRD-PARTY-NOTICES.md and ThirdPartyLicenses from your repository.
The downloadable app still requires the .NET 10 Desktop Runtime on Windows x64.

Validation: PowerShell syntax/helper tests and simulated release/backup/ZIP/
checksum/failure flows on Linux. Actual Windows process shutdown and the real
.NET publish still require running on your PC.
