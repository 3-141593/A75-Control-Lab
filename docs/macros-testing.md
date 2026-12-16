# Macro test checklist

Build the patched project in Visual Studio, exit the old tray instance, and launch the rebuilt app. Close the official driver. Keep an essential typing/recovery key unchanged for this first test.

1. Open Remap → Macro → Add macro. The in-window popup has Record, Editor and Manage pages.
2. Record: click Start recording, use the mouse to focus Notepad, type `ab`, then press F12. Return with the mouse. Review the event list in Editor. F12 itself must not appear. Recording deliberately captures all Windows keyboards while active.
3. Change a delay to `123` milliseconds, name the macro and Save macro. Invalid key names, negative delays, or an unmatched Down/Up should prevent saving without closing the popup. Actual playback scheduling is best-effort.
4. Select an unused Default-layer key such as F9, click the saved macro, and Save & apply. In Notepad, one press should produce `ab`, without F9's original action. This verifies that this firmware emits the reserved F13 trigger as expected.
5. Edit playback to Repeat while held. Hold the assigned key, then release: repeating stops and modifiers are not left held. Test Toggle by pressing the trigger twice. F12 stops either mode.
6. Create a second macro entirely in Editor with Add key press. Enter the desired key name and Down/Up delays. Save, assign another key and apply. The first macro still exists.
7. Right-click a macro → Hide. It disappears from the usual list but its assignment still plays. Show hidden macros or Manage → Show restores it. Right-click Delete requires confirmation; its assigned key stops playing and shows Deleted. Restore selected key, then Save & apply returns the original key behavior.
8. Select a different profile with different macro assignments and apply it. Check that bindings follow the successfully applied profile. A profile change cancels running playback. Failed hardware writes deactivate macro triggering until a successful apply.
9. On Fn and Fn2 layers, test a non-protected key assignment, then restore it. Original physical Fn/Fn2 and firmware recovery shortcuts remain protected. Triggering on these layers relies on firmware F13–F24 output and needs real-keyboard confirmation.
10. Restart the application: definitions and profile assignments remain saved. Apply the profile or Remap once to activate macro triggering for this session. Closing the window to the tray keeps software playback available; Exit stops it. With the app exited, assigned keys emit their reserved F13–F24 codes until restored/applied by the driver.

## Scope

Up to twelve macro assignments per profile across all three layers. F13–F24 are reserved Windows-wide while active, including the same outputs from other keyboards. Mouse recording and onboard macro storage are not implemented. Elevated/protected applications may reject injected input. Back up both `macros.json` and the profiles under `%LOCALAPPDATA%\A75 Control Lab` when moving the installation.

Validation performed for this patch: Windows-targeted Release build on Linux and automated Driver/helper tests. Interactive WPF, keyboard recording, input injection, and actual A75 F13–F24 behavior still require Windows hardware testing.

## Macro popup polish regression checks

- Click Record → Editor → Manage → Record repeatedly using the mouse, including after recording and while a valid grid cell is being edited. No extra page rebuild or flicker should occur. Arrow navigation is retained in the sidebar.
- Remap groups compact macro buttons together. Below them are Add macro, Edit macros and Show hidden macros. Edit macros opens Editor with a dropdown for existing macros. Editor has no New macro or Name controls; those remain on Record. Check dropdown selection by mouse and keyboard, including cancelling an unsaved-change prompt.
- Wait several seconds after Start recording before typing. Playback should start immediately. Existing macros also skip their first-event delay by default. Enable Include delay before the first event to deliberately honor that delay. All later event delays remain unchanged.
