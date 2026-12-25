using Microsoft.Win32;
using Driver;

namespace WpfApp;

/// <summary>Owns only A75 Control Lab's per-user Run entry. Registration
/// changes are explicit: starting the app never rewrites this entry.</summary>
public static class StartupShortcutHelper
{
    private const string APP_NAME = "A75-Control-Lab";
    private const string REGISTRY_KEY_PATH = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public static bool StartupFileExists()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(REGISTRY_KEY_PATH, false);
            return key?.GetValue(APP_NAME) is string;
        }
        catch { return false; }
    }

    public static void OnCheckChanged(bool isChecked)
    {
        try
        {
            if (isChecked)
            {
                var target = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(target))
                    throw new InvalidOperationException("Cannot determine the app's executable path.");
                using var key = Registry.CurrentUser.CreateSubKey(REGISTRY_KEY_PATH);
                if (key is null) throw new InvalidOperationException("Cannot open the Windows Run key.");
                var command = $"\"{target}\" --start-minimized" +
                    (Environment.GetCommandLineArgs().Contains("--a75-offline") ? " --a75-offline" : "");
                // Set the one value directly; never delete it as part of enable.
                key.SetValue(APP_NAME, command, RegistryValueKind.String);
                DebugLogger.Log($"Startup enabled: {APP_NAME} = {command}");
            }
            else
            {
                using var key = Registry.CurrentUser.OpenSubKey(REGISTRY_KEY_PATH, true);
                key?.DeleteValue(APP_NAME, throwOnMissingValue: false);
                DebugLogger.Log("Startup disabled: " + APP_NAME);
            }
        }
        catch (Exception ex)
        {
            DebugLogger.Log($"Startup registration failed: {ex.Message}");
            throw;
        }
    }
}
