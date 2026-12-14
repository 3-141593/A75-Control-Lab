namespace Driver;

// Transient permission, not serialized with a profile. No caller gets extra
// Fn permissions by default. This is an opt-in experimental firmware feature.
public enum A75FnPermission { Disabled, Guarded, OverrideKnownRisks }

public static class A75FnPermissions
{
    // Original A75 user manual: OS, reset and backlight shortcuts. The
    // shortcut collision for M was observed on firmware 0x0027; the other
    // single-key collisions are inferred, not tested. Use physical codes.
    private static readonly (string Code, string Label, string Reason)[] Risks =
    [
        ("m", "M", "Fn2 + M switches to Mac mode. Assigning M itself to Fn2 previously caused a USB re-enumeration and loss of driver detection. Return to Windows mode with the original Fn2 + W."),
        ("w", "W", "Fn2 + W switches to Windows mode. This assignment may trigger an OS-mode change and USB re-enumeration."),
        ("esc", "Esc", "Holding Fn2 + Esc restores factory settings. This assignment may trigger a reset and erase keyboard settings when held."),
        ("tab", "Tab", "Fn2 + Tab changes lighting colour. This assignment may change the colour unexpectedly."),
        ("left", "Left arrow", "Fn2 + Left selects the previous lighting effect. This assignment may change lighting unexpectedly."),
        ("right", "Right arrow", "Fn2 + Right selects the next lighting effect. This assignment may change lighting unexpectedly."),
        ("up", "Up arrow", "Fn2 + Up increases lighting brightness. This assignment may alter brightness unexpectedly."),
        ("down", "Down arrow", "Fn2 + Down decreases lighting brightness. This assignment may alter brightness unexpectedly.")
    ];
    public static string? RiskReason(int slot, int usage)
    {
        if(usage != -3) return null;
        var key=A75VisualLayout.Keys.FirstOrDefault(k=>k.RemapSlot==slot);
        if(key==null)return null;
        foreach(var risk in Risks)if(key.Code==risk.Code)return risk.Reason;
        return null;
    }
    public static string RiskList() => string.Join("\n\n",Risks.Select(r=>$"{r.Label} → Fn2: {r.Reason}")) +
        "\n\nThese are documented shortcut conflicts, not an exhaustive firmware audit. Only M → Fn2 has been observed to cause an OS-mode collision on this unit. Additional Fn keys may also have dual-function behavior. Original special keys remain protected; additional Fn/Fn2 assignments are supported only on the Default layer.";
    public static bool CanAssign(int layer,int slot,int usage,A75FnPermission permission)
    {
        if(usage is not (-2 or -3) || layer!=1 || !A75CapturedProtocol.IsOrdinarySlot(slot) || !A75RgbTrial.CanEditRemap(layer,slot))return false;
        return permission==A75FnPermission.OverrideKnownRisks ||
            (permission==A75FnPermission.Guarded && RiskReason(slot,usage)==null);
    }
    public static string[] DraftRisks(A75Draft draft) => draft.Remaps
        .Where(kv=>kv.Key/128==1 && RiskReason(kv.Key%128,kv.Value)!=null)
        .OrderBy(kv=>kv.Key).Select(kv=>RiskReason(kv.Key%128,kv.Value)!).ToArray();
}
