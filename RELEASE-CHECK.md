# Release audit — RC6

Baseline: RC5. No new hardware functionality. This is a cleaned release candidate, not a certified final build.

## Changes
- Obsolete version-by-version test and validation notes removed. Replaced by current README and this audit. No raw personal logs/captures were included in RC5 or RC6.
- Unsupported Turbo control hidden, underlying code kept. Experimental Fn/Fn2 permissions remain intentionally visible and accurately labelled. No new native function remaps.
- Fixed the IDE's invalid launch arguments, corrected release-script executable name, updated sound documentation and disabled forced verbose logging (normal logging retained). Build output and personal captures ignored by Git. No changes to the hardware transport or packet builders.
- Upstream source and technical docs retained; upstream auto-update entry point is a no-op and firmware endpoint fetch is disabled. Old internal Trial names, diagnostics, hidden upstream views and tests remain intentionally, not user features.

## Remaining limitations / risk
Single advanced letter-key pair, no individual RT-off/Turbo/knob/native mode toggles, unverified End performance slot, no firmware readback and no atomic multi-section write. Advanced Fn/Fn2 assignments remain opt-in and can trigger device shortcuts. External changes (including native shortcuts) can invalidate the transmission cache. Force resync after external changes. No full functional or security certification is claimed.

## Before publishing
- Run Build-and-Run.cmd on Windows; all C# tests and publish must succeed. Keep RC5 as fallback.
- Smoke test UI, global RT on/off, undo without false discard, single LW/RDT pair and normal transition, remap, lighting/global mode, tracking, tray/sidebar/hotkey/process switches, and fast-switch preference.
- Confirm profile trigger assignment isolation/duplicates and fallback on unassigned apps. Confirm audio preview, missing/invalid file fallback and persisted settings; confirm restart/maximized/startup behavior if used.
- Check the published build runs directly. Keep official driver closed. Do not use unverified firmware or intentionally reproduce risky remaps.
- Review Git diff before committing. Do not upload build folders, local logs, user profiles or capture exports. Preserve upstream MIT copyright. In a fork, review inherited GitHub workflows/issue templates separately before enabling them. No GitHub action has been performed.

## Static verification
- 24 XAML files, 3 project XML files, 15 JSON files parsed.
- All 37 Driver files and 34 test files unchanged byte-for-byte. License unchanged.
- Removed 17 historical text files:
  - `A75Lab/V1.0-RC1-VALIDATION.txt`
  - `A75Lab/V1.0-RC2-VALIDATION.txt`
  - `A75Lab/V1.0-RC3-VALIDATION.txt`
  - `A75Lab/V1.0-RC4-VALIDATION.txt`
  - `A75Lab/V1.0-RC5-VALIDATION.txt`
  - `A75Lab/V17.1-VALIDATION.txt`
  - `A75Lab/V17.3-VALIDATION.txt`
  - `A75Lab/V17.4-VALIDATION.txt`
  - `A75Lab/V18-VALIDATION.txt`
  - `A75Lab/V19-VALIDATION.txt`
  - `A75Lab/V20-VALIDATION.txt`
  - `A75Lab/V21-VALIDATION.txt`
  - `A75Lab/V04-TESTS.txt`
  - `A75Lab/V05-TESTS.txt`
  - `A75Lab/V06-TESTS.txt`
  - `A75Lab/V07-TESTS.txt`
  - `A75Lab/V08-TESTS.txt`
- Modified files:
  - `.gitignore`
  - `A75Lab/README.md`
  - `Notification-Sounds/README.txt`
  - `README.md`
  - `START-HERE.txt`
  - `WpfApp/App.xaml.cs`
  - `WpfApp/Components/A75SettingsPanel.cs`
  - `WpfApp/Components/KeyboardView/ModeStrip.xaml`
  - `WpfApp/MainWindow.xaml.cs`
  - `WpfApp/Program.cs`
  - `WpfApp/Properties/launchSettings.json`
  - `WpfApp/WpfApp.csproj`
  - `tools/release.ps1`

.NET SDK and Windows runtime unavailable in packaging environment: C# compilation, tests, UI, audio, and USB hardware verification were not run. The cleanup must pass the above Windows checks before tagging v1.0.

## RC7 follow-up
Expanded standard HID remapping to navigation/modifier switches and reversible Fn2 lighting bindings. Kept physical Fn/Fn2, reset and OS-mode shortcuts protected; additional Fn/Fn2 destination permissions unchanged. Added regression tests. Newly unlocked mappings require Windows/hardware validation.

## RC8 follow-up
Expanded Large keys and Modifiers destination menus with standard keyboard-page usages, including App/Menu, ISO/non-US keys and Right Ctrl. The additional modifier representation follows the standard HID mask and still needs physical confirmation. Consumer/media codes remain blocked until original A75 captures establish their encoding. Existing Fn/Fn2 permissions and reserved source slots are unchanged.

## RC9.2 follow-up

- Restore the existing window when the pinned shortcut or another ordinary launch starts a duplicate process. Startup-minimized duplicate launches remain quiet. No takeover or USB restart.
- Settings > General and the tray share the same auto-sync and faster-switch preference methods. Disabling auto-sync disables faster timing; existing fault handling and no-startup-write behavior remain.
- Original-A75 live tracking displays a bar and percentage of the 0–255 sensor range (below 20 counts hidden), not physical travel. Packet decoding and actuation limits are unchanged.
- Framework-dependent packaging is now the default. The release helper packages all files and notices into a ZIP, not just the exe. The previous RC6–RC8 sections are historical.
- Before publishing: run Release tests; verify X/Alt+F4 hides to tray, shortcut restores, tray double-click restores, minimize/maximize state, no duplicate process, settings and tray toggles agree, quick switch is disabled with auto-sync off, and live tracking displays a sensor percentage and bar. Test the extracted ZIP. Do not remove the previous working release until the new build passes.
