<div align="center">
  <img src="WpfApp/Resources/drunkdeer-control-logo.png" alt="A75 Control Lab icon" width="82" />

  <h1>A75 Control Lab</h1>
  <p><b>A dedicated Windows companion for the original DrunkDeer A75.</b></p>
  <p>Per-key tuning · RGB customization · System tray & automatic profile switching</p>
  <p>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-6C419A?style=flat-square" alt="Windows 10 and 11" />
    <img src="https://img.shields.io/badge/keyboard-A75%20ANSI-6C419A?style=flat-square" alt="Original A75 ANSI" />
    <img src="https://img.shields.io/badge/firmware-0.039-6C419A?style=flat-square" alt="Firmware 0.039" />
    <img src="https://img.shields.io/badge/license-MIT-6C419A?style=flat-square" alt="MIT" />
  </p>
  <p><a href="../../releases"><b>Download for Windows</b></a> · <a href="#features">Features</a> · <a href="#system-tray">System tray</a> · <a href="#installation">Installation</a> · <a href="#compatibility">Compatibility</a> · <a href="#known-limitations">Known limitations</a></p>
</div>

A75 Control Lab is an unofficial fork of [svumo/DrunkDeer-Control](https://github.com/svumo/DrunkDeer-Control), tailored specifically to the original A75. It combines a unified dark keyboard editor with locally saved profiles and automatic switching by hotkey or foreground application. It stays in the Windows system tray so profiles can switch while you play or work, without keeping the editor open.

> **Original A75 only.** This project is not affiliated with DrunkDeer. The current release is **v1.0.0-rc.9.4**, a release candidate. Core functionality, including multimedia remapping, has been tested on the development keyboard. Not every remapping destination and combination has been individually verified. Other firmware versions and configurations are not supported. Do not flash or downgrade your keyboard just to use this utility.

<p align="center">
  <img src="docs/screenshots/performance.png" alt="A75 Control Lab performance editor with per-key actuation and Rapid Trigger sensitivity" width="100%" />
</p>

## Features

| Performance | Remapping & lighting | Profile management |
| --- | --- | --- |
| Per-key actuation, 0.2–2.0 mm | Default, Fn and Fn2 layers | Sidebar and system-tray switching |
| Global Rapid Trigger with per-key sensitivities | Standard RGB effects and custom per-key colours | Profile-specific hotkeys |
| Last Win (SOCD) and Release Dual Trigger | Navigation, modifiers and multimedia keys | Foreground application triggers |
| Live analog travel visualization | Global or profile-specific lighting | Selective synchronization and optional faster switching |

Other conveniences include multi-key selection, offline editing, startup registration, non-blocking profile notifications, a customizable sound library and missing-audio-file fallback.

### Remapping

Configure the Default, Fn and Fn2 layers, including standard keyboard, numpad, navigation, modifier and multimedia destinations. The seven multimedia actions are Volume Up, Volume Down, Previous Track, Next Track, Mute, Play/Pause and Stop.

![Remap editor with multimedia destinations](docs/screenshots/remap.png)

### Macros

Open **Remap → Macro → Add macro** for the settings-style **Record / Editor / Manage** popup. Record keyboard input, or create Down/Up events manually; delays are editable as integer milliseconds before each event. F12 stops recording or playback. Every Down must have a matching Up. Playback starts immediately by default; enable **Include delay before the first event** to preserve an intentional leading wait. New recordings exclude the time spent moving to the target window before the first key.

Use **Edit macros** below the compact macro buttons to open Editor and select an existing macro from its dropdown. New macro and Name controls are on Record only. Choose **Once**, **Repeat while held**, or **Toggle** playback. Save the macro, select a physical key and Default/Fn/Fn2 layer, click the macro, then **Save & apply**. Right-click a macro to Edit, Hide/Show, or Delete. Manage also lists hidden macros. Hiding keeps assignments active; deleting removes the library item and stops its assignments. Restore or reassign those keys and apply afterward.

These are Windows software macros, not onboard storage. The app must remain running; apply a saved profile or Remap again after restarting to activate its macro assignments. Each profile can reserve up to twelve distinct F13–F24 outputs as macro triggers across its three layers. The Windows hook cannot distinguish keyboards, so those reserved outputs from another keyboard also trigger macros while active. When the app exits, the keyboard retains F13–F24 assignments until another profile/remap is applied. Do not assign essential recovery keys. Original protected firmware shortcuts remain protected.

Macros are stored in `%LOCALAPPDATA%\A75 Control Lab\macros.json`; profile files store their assignments. Back up both when moving installations. Recording captures keyboard events only during an explicitly started recording; avoid entering private information then. No mouse actions are recorded. Windows input injection may be blocked in elevated applications or applications that reject synthetic input. Millisecond delays are editable but actual scheduling is best-effort.

### RGB lighting

Choose built-in effects with animated previews, or paint individual keys in Custom light mode. Previews are visual simulations calibrated from recordings, not hardware readback. As such, the animations or the playback speed may not perfectly mirror the keyboard. Keep lighting global across profiles or let each profile use its own saved configuration.

![Custom RGB lighting editor](docs/screenshots/lighting.png)

## System tray

The tray is the normal background mode, not a separate program. Look beside the Windows clock (or under the **^** hidden-icons menu) for the A75 Control Lab icon.

- **Double-click** the icon or launch the pinned taskbar/desktop shortcut again to restore the existing window.
- **Right-click** the icon to select a saved profile directly, toggle **Automatically switch profiles** or **Faster profile switching**, or choose **Exit** to stop the application completely.
- Closing the main window (X or Alt+F4) hides it to the tray; the minimize button minimizes the window normally. Hotkeys and foreground-app profile switching continue while the app is running.
- In **Settings → General**, the same automatic switching and **Quick switch** preferences are available. Quick switch requires automatic switching. Use conservative timing if you encounter instability.
- Optional launch on Windows startup starts minimized. Keep the executable and its DLLs together in a permanent folder. Exit via the tray before replacing files or running the official driver.

## Compatibility

| | Supported target |
| --- | --- |
| Keyboard | **Original DrunkDeer A75 (ANSI)** |
| Firmware | **0.039** / `0x0027` |
| USB identity | `352D:2383` in Windows mode; model type 75 |
| OS | Windows 10/11, x64 |
| Runtime | .NET 10 Desktop Runtime (Windows x64) |

A75 Pro, A75 Ultra, A75 Master and other DrunkDeer keyboards are not supported by this fork. Upstream code and reference documents for other models remain in the repository but do not imply compatibility. Device and firmware checks restrict hardware writes to the supported target.

## Installation

### Download a release

**Requirement:** Install the [.NET 10 Desktop Runtime (Windows x64)](https://dotnet.microsoft.com/download/dotnet/10.0) from Microsoft before launching the application. Choose the **Desktop Runtime**, not the ASP.NET Core Runtime. The .NET SDK is not required for running the published application.

1. Download `A75-Control-Lab-v1.0-RC9.4-Windows-x64.zip` from this fork's [Releases](../../releases) section.
2. Extract the ZIP to a permanent folder. Keep all included DLLs, configuration files and license notices together.
3. Close the official DrunkDeer driver and any running A75 Control Lab instance.
4. Launch `A75 Control Lab.exe`.

The release is framework-dependent: the .NET runtime is installed separately rather than bundled with the executable. The application is unofficial and unsigned; verify the release checksum and build from source if you prefer. Do not bypass a security warning without verifying the file.

### Build from source

Install the official [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows and obtain the source using **Code → Download ZIP** or by cloning this fork. NuGet restore requires internet access.

Exit the official DrunkDeer driver and any running A75 Control Lab instance. Extract the full source archive and open PowerShell in the repository root. Use the following commands to reproduce the framework-dependent release build (use a clean output directory):

```powershell
dotnet test .\tests\Driver.Tests\DrunkDeer.Tests.csproj -c Release
dotnet publish .\WpfApp\WpfApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -p:IncludeAllContentForSelfExtract=false -o ..\A75-Release-Final
Copy-Item LICENSE, THIRD-PARTY-NOTICES.md, ThirdPartyLicenses -Destination ..\A75-Release-Final -Recurse -Force
```

Stop if tests, publishing or license copying fails. Launch `../A75-Release-Final/A75 Control Lab.exe` after a successful build. Keep all published DLLs and license files together. The legacy `Build-and-Run.cmd`, `Run.cmd` and `Run-Offline.cmd` scripts still use `A75Lab/build`; they do not launch this separate release folder. `Build-and-Run.cmd` replaces that generated folder, so do not store personal files there.

For development in Visual Studio 2026, open `DrunkDeerDriver.sln`, set `WpfApp` as the startup project and use Ctrl+F5 for incremental builds. See [START-HERE.txt](START-HERE.txt) for additional information.

## Using the app

- **Performance:** Select keys individually or as a group, adjust actuation and sensitivity, and use **Save & apply**. Global RT controls the whole keyboard. Tracking displays a bar and percentage of the reported 0–255 sensor range, not physical switch travel; values below 20 counts are filtered out. The 2.0 mm actuation setting limit is separate from the live sensor range. See [tracking research](docs/a75-tracking-research.md).
- **Remap:** Choose a layer and destination key. Ordinary HID remaps include navigation and modifier keys. Original physical Fn/Fn2 and Fn2+Esc/W/M recovery shortcuts remain protected. Replacing native lighting shortcuts is optional and reversible. Extra physical Fn/Fn2 assignments require opt-in; potentially hazardous assignments have specific warnings. Avoid these unless you understand the firmware shortcuts.
- **Lighting:** Select an effect or custom colours. In Global mode, lighting stays independent of profiles. In Profile-specific mode, the selected profile's saved lighting is restored when switching.
- **Profiles:** Click a saved profile, use its hotkey, or assign an executable in its three-dot menu. Automatic switching uses saved settings. The refresh icon beside PROFILES forces a complete synchronization.
- **Settings:** Manage launch on startup, automatic profile switching, Quick switch, visual notifications, sound selection and notification duration. Open or import into the sound folder directly from the Notifications page. WAV, MP3, FLAC, Ogg Vorbis, AAC/M4A, WMA and AIFF are supported, subject to codec availability. Custom files are limited to 10 MB and playback to ten seconds.

### Notification settings

![Notification and custom sound settings](docs/screenshots/settings.png)

## Profile switching: what to expect

The keyboard holds the active settings, while the application stores your profiles locally. Switching requires sending configuration reports over USB. Identical sections are normally skipped; remap and advanced-mode changes may require a complete sequence for compatibility.

| Change | Typical programmed delay* |
| --- | ---: |
| Lighting only | A fraction of a second |
| Performance only | A few tenths of a second |
| Full ordinary profile | Around 1–2 seconds, potentially longer |
| Advanced-mode transition | May take longer |

*These are approximate expectations, not measured performance guarantees. Device response, scheduling and profile content affect the actual time. Optional faster switching reduces ordinary delays; conservative timing is available if you encounter instability. Foreground-app triggers also have a debounce to avoid repeated writes.*

The synchronization cache reflects **successfully transmitted packets**, not independent firmware readback. Native shortcuts and changes from another driver can leave the hardware different from the cached state. Use the refresh icon to force synchronization after such changes. Avoid typing while large configurations are being sent.

## Known limitations

- Rapid Trigger is global on this target; individual RT-off is not supported. Downstroke sensitivity is limited by the remaining configured travel: actuation point + downstroke sensitivity must normally be at most 2.0 mm. At AP 2.0 mm the captured firmware format uses a special 0.01 mm floor. This floor is not RT-off.
- Last Win and RDT support one distinct letter-key pair per profile; the paired keys must retain their normal Default mappings. Multiple pairs are not validated.
- Additional physical Fn/Fn2 destinations are experimental and excluded from unattended full-profile switching. Some combinations can change USB OS mode or trigger a reset.
- Navigation/modifier remaps use captured table positions and standard entry formats. The Large keys and Modifiers menus include App/Menu, ISO/non-US keyboard usages and Right Ctrl. Seven multimedia destinations use captured original-A75 firmware commands. Not every destination and key combination has been individually verified.
- Turbo Mode, native mode-function remapping and volume-knob customization are not supported. The End key performance-slot discrepancy (99 vs 100) remains unresolved.
- Do not use the official driver concurrently. Tracking or configuration can fail if another application accesses the same HID interface.
- USB writes are not atomic. An interrupted operation can leave partially applied settings; failures disable automatic switching for the session. No firmware flashing or automatic upstream updates are provided.

## Troubleshooting

| Problem | Suggested action |
| --- | --- |
| Application asks for .NET or fails to launch | Install the .NET 10 Desktop Runtime (Windows x64) and ensure all extracted release files remain together. |
| Keyboard not detected | Confirm original A75, Windows USB mode and firmware 0.039. Exit other drivers and reconnect. |
| Profile not applied as expected | Use the refresh icon to force resynchronization; ensure you saved the intended profile. |
| Switching seems slow | Try the optional faster switching setting; revert if it becomes unreliable. |
| Tracking stops unexpectedly | Close the official driver and restart this app. |
| Unexpected remap or OS mode | Stop using the experimental assignment, restore Windows mode and reconnect. Keep a backup keyboard available. |
| Missing custom notification audio | Select another file in Settings. The app falls back to a Windows sound when a selected file is missing or unreadable. |

Back up your original settings and profiles before making changes. For bug reports, include the app version, model and firmware, reproduction steps and relevant diagnostics. Review logs before sharing; do not post private profile data, personal paths or raw captures unnecessarily.

## Credits & license

Based on [DrunkDeer Control by svumo](https://github.com/svumo/DrunkDeer-Control). Thanks to the upstream maintainers and contributors for the original application and protocol research. The original copyright and [MIT license](LICENSE) are retained. Third-party components remain subject to their respective licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [ThirdPartyLicenses/](ThirdPartyLicenses/) for the accompanying license and notice texts.

This is an independent community project, provided as-is without warranty.
