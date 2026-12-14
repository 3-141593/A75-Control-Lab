namespace WpfApp.Profile;

// UI-thread-only state for the guarded, session-local switch debounce.
// No HID access; a pending target is consumed at most once.
internal sealed class A75SwitchQueue<T> where T : class
{
    private T? pending;
    public bool Enabled { get; private set; }

    public void SetEnabled(bool enabled)
    {
        pending = null;
        Enabled = enabled;
    }

    public bool Queue(T target)
    {
        if (!Enabled) return false;
        pending = target;
        return true;
    }

    public void Cancel() => pending = null;

    public T? Take()
    {
        var target = Enabled ? pending : null;
        pending = null;
        return target;
    }
}
