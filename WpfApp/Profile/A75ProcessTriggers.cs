using Driver;

namespace WpfApp.Profile;

// Executable paths (not process names) identify foreground triggers.
internal static class A75ProcessTriggers
{
    internal static string Key(string? path) => (path ?? string.Empty).Trim().Replace('/', '\\');

    internal static bool Same(string? first, string? second) =>
        StringComparer.OrdinalIgnoreCase.Equals(Key(first), Key(second));

    internal static string[] Unique(IEnumerable<string> paths) => paths
        .Where(p => Key(p).Length > 0)
        .DistinctBy(Key, StringComparer.OrdinalIgnoreCase).ToArray();

    internal static ProfileItem[] Owners(IEnumerable<ProfileItem> profiles, string? path) =>
        Key(path).Length == 0 ? [] : profiles.Where(p => p.ProcessTriggers.Any(t => Same(t, path))).ToArray();

    internal static ProfileItem? OtherOwner(IEnumerable<ProfileItem> profiles, ProfileItem target, string path) =>
        Owners(profiles, path).FirstOrDefault(p => !ReferenceEquals(p, target));
}
