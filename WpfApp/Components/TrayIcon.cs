using Driver;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WpfApp.Profile;
using MessageBox = System.Windows.Forms.MessageBox;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;

namespace WpfApp.Components;

public sealed class ProfileItemToolStripItem : ToolStripMenuItem
{
    private readonly ProfileManager profileManager;
    public readonly ProfileItem profileItem;
    public readonly bool isSelected;

    public ProfileItemToolStripItem(ProfileManager profileManager, ProfileItem profileItem, bool isSelected)
    {
        this.profileManager = profileManager;
        this.profileItem = profileItem;
        this.isSelected = isSelected;
        Text = profileItem.Name;
        if (isSelected )
        {
            Image = ProjectResources.app_logo.ToBitmap();
        }
        DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
    }

    protected override void OnClick(EventArgs e)
    {
        profileManager.SwitchTo(profileItem);
        base.OnClick(e);
    }
}

public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly A75NotificationSound sound = new();
    private A75NotificationWindow? notification;
    private readonly ProfileManager profileManager;
    public Action DoubleClick = () => { };
    public Action AppShouldClose = () => { };

    public TrayIcon(ProfileManager profileManager)
    {
        this.profileManager = profileManager;
        this.profileManager.CurrentProfileChanged += ProfileChanged;
        this.profileManager.ProfileCollectionChanged += ProfileCollectionChanged;
        icon = new()
        {
            Icon = ProjectResources.app_logo,
            Visible = true
        };
        // Keep the shared tray icon alive after every notification.
        profileManager.A75PushCompleted += OnA75PushCompleted;
        icon.DoubleClick += new EventHandler(TrayIconOnClick);
        icon.ContextMenuStrip = CreateContextMenu();
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(ValidateSoundOnStartup));
    }

    private void OnA75PushCompleted(long request, string name, ProfileManager.PushResult result)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;
        dispatcher.BeginInvoke(new Action(() =>
        {
            if (disposed || !profileManager.IsLatestA75Request(request) || result.Superseded) return;
            var prefs = profileManager.A75NotificationSettings;
            bool ok = result.Ok && !result.Disconnected && result.BlockedReason is null;
            // An identical profile is a successful no-op, not a failure or a new transmission.
            if(ok && result.PacketCount==0)return;
            try
            {
                if (ok ? prefs.A75Notify : prefs.A75Warn)
                    ShowNotification(ok ? name + " · Profile sent" : name + " · Sync failed",
                        ok ? "Configuration reports sent to keyboard."
                           : result.BlockedReason ?? (result.Disconnected ? "Keyboard disconnected." : "Configuration may be partial."), !ok);
                if (ok && prefs.A75Sound) PlaySound(prefs.A75SoundFile);
            }
            catch (Exception ex) { DebugLogger.Log($"A75 tray feedback: {ex.Message}"); }
        }));
    }
    private void ShowNotification(string title, string detail, bool warning)
    {
        try
        {
            notification?.Close();
            var next = new A75NotificationWindow(title, detail, warning, profileManager.A75NotificationSettings.A75NotificationDurationMs);
            notification = next;
            next.Closed += (_, _) => { if (ReferenceEquals(notification,next)) notification=null; };
            next.Show();
        }
        catch (Exception ex) { DebugLogger.Log("A75 notification: " + ex.Message); }
    }
    private void ValidateSoundOnStartup()
    {
        if(disposed)return;
        try { A75NotificationSound.EnsureFolder(); } catch(Exception ex) { DebugLogger.Log("A75 sound folder: " + ex.Message); }
        try { A75NotificationSound.Validate(profileManager.A75NotificationSettings.A75SoundFile); }
        catch(Exception ex) { UseSoundFallback(ex); }
    }
    private void UseSoundFallback(Exception ex)
    {
        DebugLogger.Log("A75 sound unavailable: " + ex.Message);
        var prefs=profileManager.A75NotificationSettings;
        try { prefs.A75SoundFile=A75NotificationSound.WindowsFallback; prefs.Save(); }
        catch(Exception saveError) { DebugLogger.Log("A75 sound preference: " + saveError.Message); }
        ShowNotification("Notification sound unavailable", "Using the Windows sound. Choose another audio file in Settings.", true);
    }
    internal void PlaySound(string path)
    {
        try { sound.Play(path); }
        catch(Exception ex)
        {
            UseSoundFallback(ex);
            try { sound.Play(A75NotificationSound.WindowsFallback); } catch(Exception error) { DebugLogger.Log("A75 fallback sound: " + error.Message); }
        }
    }
    private ContextMenuStrip CreateContextMenu()
    {
        ContextMenuStrip menu = new();
        
        var items = profileManager.Profiles.Select(profile => new ProfileItemToolStripItem(profileManager, profile, profileManager.IsSelected(profile))).ToArray();
        menu.Items.AddRange(items);
        menu.Items.Add(new ToolStripSeparator());
        if(A75RgbTrial.Enabled)
        {
            var auto = new ToolStripMenuItem("Automatically switch profiles")
            { Checked = profileManager.A75AutoSyncEnabled };
            menu.Opening += (_, _) => auto.Checked = profileManager.A75AutoSyncEnabled;
            auto.Click += (_, _) =>
            {
                if (profileManager.A75AutoSyncEnabled) { profileManager.SetA75AutoSync(false); profileManager.A75NotificationSettings.A75AutoSwitch=false; profileManager.A75NotificationSettings.Save(); auto.Checked = false; return; }
                try { profileManager.SetA75AutoSync(true); profileManager.A75NotificationSettings.A75AutoSwitch=true; if(profileManager.A75NotificationSettings.A75FastSwitch)profileManager.SetA75FastSync(true); profileManager.A75NotificationSettings.Save(); auto.Checked = true; }
                catch (Exception ex) { MessageBox.Show(ex.Message, "A75 profile switching"); }
            };
            menu.Items.Add(auto);
            var fast = new ToolStripMenuItem("Faster profile switching")
            { Checked = profileManager.A75FastSyncEnabled, Enabled = profileManager.A75AutoSyncEnabled };
            menu.Opening += (_, _) => { fast.Checked=profileManager.A75FastSyncEnabled; fast.Enabled=profileManager.A75AutoSyncEnabled; };
            fast.Click += (_, _) =>
            {
                if(profileManager.A75FastSyncEnabled) { profileManager.SetA75FastSync(false); profileManager.A75NotificationSettings.A75FastSwitch=false; profileManager.A75NotificationSettings.Save(); fast.Checked=false; return; }
                try { profileManager.SetA75FastSync(true); profileManager.A75NotificationSettings.A75FastSwitch=true; profileManager.A75NotificationSettings.Save(); fast.Checked=true; }
                catch(Exception ex) { MessageBox.Show(ex.Message,"A75 profile switching"); }
            };
            menu.Items.Add(fast);
        }
        menu.Items.Add(new ToolStripSeparator());
        var exit = new ToolStripMenuItem() { Text = "Exit", DisplayStyle = ToolStripItemDisplayStyle.Text };
        exit.Click += (sender, e) => AppShouldClose.Invoke();
        menu.Items.Add(exit);
        return menu;
    }

    void TrayIconOnClick(object? sender, EventArgs e)
    {
        DoubleClick.Invoke();
    }

    private void ProfileCollectionChanged(ProfileItem[] _)
    {
        icon.ContextMenuStrip = CreateContextMenu();
    }

    private void ProfileChanged(int index, ProfileItem item)
    {
        icon.Text = string.Format("Current Profile: {0}", item.Name);
        icon.ContextMenuStrip = CreateContextMenu();
    }

    private bool disposed;

    // Idempotent: MainWindow.ShutdownApp disposes it as soon as Exit is
    // chosen (so the icon disappears immediately), and Program.Main calls
    // App.Application_Exit again after the dispatcher stops.
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        profileManager.A75PushCompleted -= OnA75PushCompleted;
        profileManager.CurrentProfileChanged -= ProfileChanged;
        profileManager.ProfileCollectionChanged -= ProfileCollectionChanged;
        profileManager.SetA75AutoSync(false);
        sound.Dispose();
        notification?.Close();
        icon.Visible = false;
        icon.Dispose();
    }
}
