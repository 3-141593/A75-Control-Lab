using System;
using System.Windows;
using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;

namespace WpfApp.Components.KeyboardView;

// Per-pair AP/DS/US drawer for Release Dual-Trigger. Opens when the user
// commits a new RDT pair (after the second key pick) or clicks an existing
// chip. The drawer is a "thin" editor: it emits value-changed events with
// the new value; the parent (KeyboardPerformanceView) owns the writeback
// into `_caps[pressSlot]` / `_caps[releaseSlot]` and the persistence /
// auto-sync side-effects.
//
// AP is shared by the pair — the official driver exposes a single
// trigger-point slider for both pair members. We mirror that by writing
// the same AP value to both slots on ApValueChanged.
public partial class RdtPairDrawer : UserControl
{
    public RdtPairDrawer() { InitializeComponent(); }

    // Suppression flag so SetValues(...) does not echo programmatic slider
    // assignments back through the value-changed events. Mirrors the
    // pattern used by ActuationDrawer.
    private bool _suppress;

    public event EventHandler<double>? ApValueChanged;
    public event EventHandler<double>? DsValueChanged;
    public event EventHandler<double>? UsValueChanged;
    public event EventHandler? CloseRequested;

    // The press/release slot pair this drawer is currently editing. Stored
    // so the parent doesn't have to thread it through every event; the
    // parent reads these on each value-changed callback to know which slots
    // to write to.
    public byte PressSlot { get; private set; }
    public byte ReleaseSlot { get; private set; }

    public void SetPair(byte pressSlot, string pressLabel,
                        byte releaseSlot, string releaseLabel,
                        double ap, double ds, double us, bool originalA75=false)
    {
        PressSlot = pressSlot;
        ReleaseSlot = releaseSlot;

        TitleText.Text = $"{pressLabel} → {releaseLabel}";
        DsKeyLabel.Text = $"{pressLabel} · on press";
        ApHeading.Text = originalA75 ? "Trigger point (press key)" : "Trigger point (shared)";
        UsKeyLabel.Text = $"{(originalA75 ? pressLabel : releaseLabel)} · on release";

        _suppress = true;
        try
        {
            ApSlider.Value = Clamp(Math.Round(ap, 1, MidpointRounding.AwayFromZero), ApSlider.Minimum, ApSlider.Maximum);
            DsSlider.Value = Clamp(Math.Round(ds, 1, MidpointRounding.AwayFromZero), DsSlider.Minimum, DsSlider.Maximum);
            UsSlider.Value = Clamp(Math.Round(us, 1, MidpointRounding.AwayFromZero), UsSlider.Minimum, UsSlider.Maximum);
            ApValue.Text = $"{ApSlider.Value:0.0} mm";
            DsValue.Text = $"{DsSlider.Value:0.0} mm";
            UsValue.Text = $"{UsSlider.Value:0.0} mm";
        }
        finally { _suppress = false; }
    }

    private void ApSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        ApValue.Text = $"{e.NewValue:0.0} mm";
        if (_suppress) return;
        ApValueChanged?.Invoke(this, Math.Round(e.NewValue, 1, MidpointRounding.AwayFromZero));
    }

    private void DsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        DsValue.Text = $"{e.NewValue:0.0} mm";
        if (_suppress) return;
        DsValueChanged?.Invoke(this, Math.Round(e.NewValue, 1, MidpointRounding.AwayFromZero));
    }

    private void UsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UsValue.Text = $"{e.NewValue:0.0} mm";
        if (_suppress) return;
        UsValueChanged?.Invoke(this, Math.Round(e.NewValue, 1, MidpointRounding.AwayFromZero));
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private static double Clamp(double v, double lo, double hi)
        => v < lo ? lo : (v > hi ? hi : v);
}
