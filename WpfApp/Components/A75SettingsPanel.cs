using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using UserControl = System.Windows.Controls.UserControl;
using TextBlock = System.Windows.Controls.TextBlock;
using StackPanel = System.Windows.Controls.StackPanel;
using Orientation = System.Windows.Controls.Orientation;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Dock = System.Windows.Controls.Dock;
using Style = System.Windows.Style;
using ScrollViewer = System.Windows.Controls.ScrollViewer;
using ListBox = System.Windows.Controls.ListBox;

namespace WpfApp.Components;

// In-window settings overlay: no separate top-level window or modal system dialog.
internal sealed class A75SettingsPanel : UserControl
{
    private readonly Settings prefs;
    private readonly TrayIcon tray;
    private readonly WpfApp.Profile.ProfileManager profiles;
    private CheckBox? autoSwitch, quickSwitch;
    private readonly StackPanel body = new();
    private readonly TextBlock message = new() { TextWrapping=TextWrapping.Wrap, FontSize=12, Margin=new Thickness(0,10,0,0) };
    private ComboBox? sounds;
    private bool loading;
    private sealed record SoundChoice(string Title,string Path) { public override string ToString()=>Title; }
    private static Brush Ink=>new SolidColorBrush(Color.FromRgb(238,238,244));
    private static Brush Muted=>new SolidColorBrush(Color.FromRgb(163,175,190));
    private static TextBlock Text(string s, int size=13, bool heading=false) => new() {Text=s,FontSize=size,Foreground=heading?Ink:Muted,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
    private Button MakeButton(string label, Action action)
    {
        var button=new Button {Content=label,Margin=new Thickness(0,3,8,5),Padding=new Thickness(10,6,10,6),MinHeight=32,HorizontalAlignment=HorizontalAlignment.Left};
        if(TryFindResource("A75EditorButton") is Style style)button.Style=style;
        button.Click+=(_,_)=>{try{action();}catch(Exception ex){Tell(ex.Message,true);}};
        return button;
    }
    internal A75SettingsPanel(Settings prefs,TrayIcon tray,WpfApp.Profile.ProfileManager profiles,Action close)
    {
        this.prefs=prefs; this.tray=tray; this.profiles=profiles;
        Loaded += (_,_) => { profiles.A75SwitchStateChanged -= RefreshSwitchControls; profiles.A75SwitchStateChanged += RefreshSwitchControls; RefreshSwitchControls(); };
        Unloaded += (_,_) => profiles.A75SwitchStateChanged -= RefreshSwitchControls;
        IsVisibleChanged += (_,_) => { if(IsVisible) RefreshSwitchControls(); };
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/A75EditorStyles.xaml",UriKind.Absolute)});
        Foreground=Ink;
        var root=new Grid();root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(175)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var header=Text("Settings",21,true);header.Margin=new Thickness(0,0,0,16);Grid.SetColumnSpan(header,2);root.Children.Add(header);
        var nav=new ListBox {Background=new SolidColorBrush(Color.FromRgb(16,25,35)),Foreground=Ink,BorderThickness=new Thickness(0),Margin=new Thickness(0,0,16,0),Padding=new Thickness(4)};
        foreach(var label in new[]{"General","Notifications"}) nav.Items.Add(label);
        Grid.SetRow(nav,1);root.Children.Add(nav);
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=body,MinHeight=295,MaxHeight=430};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        var footer=new DockPanel {Margin=new Thickness(0,12,0,0)};Grid.SetRow(footer,2);Grid.SetColumnSpan(footer,2);
        var closeButton=MakeButton("Done",close);DockPanel.SetDock(closeButton,Dock.Right);footer.Children.Add(closeButton);footer.Children.Add(Text($"A75 Control Lab · v{UpdateChecker.CurrentLabel} · Settings save automatically",11));root.Children.Add(footer);
        nav.SelectionChanged+=(_,_)=>{if(nav.SelectedIndex<0)return;Populate(nav.SelectedIndex);scroll.ScrollToTop();};Content=root;nav.SelectedIndex=0;
    }
    private void Tell(string text,bool warning=false)
    {
        message.Text=text;message.Foreground=new SolidColorBrush(warning?Color.FromRgb(244,188,110):Color.FromRgb(151,220,185));
    }
    private void Toggle(string label,bool value,Action<bool> set)
    {
        var check=new CheckBox {Content=label,IsChecked=value,Foreground=Ink,Margin=new Thickness(0,3,0,10),Padding=new Thickness(4)};
        check.Click+=(_,_)=>{try{set(check.IsChecked==true);prefs.Save();}catch(Exception ex){Tell(ex.Message,true);}};
        body.Children.Add(check);
    }
    private void RefreshSwitchControls()
    {
        if(autoSwitch is null || quickSwitch is null)return;
        autoSwitch.IsEnabled=Driver.A75RgbTrial.Enabled;
        autoSwitch.IsChecked=profiles.A75AutoSyncEnabled;
        quickSwitch.IsEnabled=Driver.A75RgbTrial.Enabled && profiles.A75AutoSyncEnabled;
        quickSwitch.IsChecked=profiles.A75FastSyncEnabled;
    }
    private CheckBox SwitchControl(string label,Action<bool> set)
    {
        var check=new CheckBox {Content=label,Foreground=Ink,Margin=new Thickness(0,3,0,10),Padding=new Thickness(4)};
        check.Click+=(_,_)=>{try{set(check.IsChecked==true);Tell("Profile switching preference saved.");}catch(Exception ex){Tell(ex.Message,true);}finally{RefreshSwitchControls();}};
        body.Children.Add(check);
        return check;
    }
    private void Populate(int page)
    {
        body.Children.Clear();sounds=null;autoSwitch=null;quickSwitch=null;message.Text="";
        if(page==0)
        {
            body.Children.Add(Text("Application",18,true));
            Toggle("Launch on Windows startup",StartupShortcutHelper.StartupFileExists(),on=>{
                StartupShortcutHelper.OnCheckChanged(on);
                if(StartupShortcutHelper.StartupFileExists()!=on)throw new IOException("Windows startup registration did not change.");
                Tell(on?"Startup enabled.":"Startup disabled.");
            });
            body.Children.Add(Text("Starts in the tray after Windows finishes starting (normally about 18 seconds or longer). Manual launches are immediate. Keep the published executable in a permanent folder. The last maximized state is restored when opening the window."));
            body.Children.Add(Text("Profile switching",18,true));
            autoSwitch=SwitchControl("Automatically switch profiles",profiles.SetA75AutoSwitchPreference);
            body.Children.Add(Text("Synchronize saved profiles selected from the sidebar, tray, hotkeys or foreground applications. Turning this off does not prevent manual Save & apply."));
            quickSwitch=SwitchControl("Quick switch (faster profile switching)",profiles.SetA75FastSwitchPreference);
            body.Children.Add(Text("Uses the existing faster timing for eligible profile changes. Turn off if switching is unstable. Requires automatic switching; unavailable in offline mode."));
            RefreshSwitchControls();
            body.Children.Add(Text("The app stays in the system tray when closed. Double-click its tray icon or reopen its shortcut to restore the window."));
        }
        else if(page==1)
        {
            body.Children.Add(Text("Notifications",18,true));
            Toggle("Show profile-switch notification",prefs.A75Notify,v=>prefs.A75Notify=v);
            Toggle("Play confirmation sound",prefs.A75Sound,v=>prefs.A75Sound=v);
            Toggle("Show failure notifications",prefs.A75Warn,v=>prefs.A75Warn=v);
            body.Children.Add(Text("Notification duration",13,true));
            var duration=new ComboBox{MinWidth=140,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};
            foreach(int ms in new[]{2000,2500,3000,3500,4000,5000,10000}.Append(prefs.A75NotificationDurationMs).Distinct().OrderBy(x=>x)) duration.Items.Add(new System.Windows.Controls.ComboBoxItem{Content=$"{ms/1000.0:0.#} seconds",Tag=ms});
            duration.SelectedItem=duration.Items.Cast<System.Windows.Controls.ComboBoxItem>().First(x=>(int)x.Tag==prefs.A75NotificationDurationMs);
            duration.SelectionChanged+=(_,_)=>{if(duration.SelectedItem is System.Windows.Controls.ComboBoxItem c){try{prefs.A75NotificationDurationMs=(int)c.Tag;prefs.Save();}catch(Exception ex){Tell(ex.Message,true);}}};
            body.Children.Add(duration);
            body.Children.Add(Text("Notification sound",13,true));
            sounds=new ComboBox{MinWidth=240,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,0,0,6)};
            sounds.DropDownOpened+=(_,_)=>RefreshSounds();
            sounds.SelectionChanged+=(_,_)=>{if(loading||sounds?.SelectedItem is not SoundChoice choice)return;try{A75NotificationSound.Validate(choice.Path);prefs.A75SoundFile=choice.Path;prefs.Save();Tell("Sound selected.");}catch(Exception ex){Tell(ex.Message,true);RefreshSounds();}};
            body.Children.Add(sounds);RefreshSounds();
            var buttons=new WrapPanel();buttons.Children.Add(MakeButton("Preview",()=>tray.PlaySound(prefs.A75SoundFile)));buttons.Children.Add(MakeButton("Open sounds folder",()=>{A75NotificationSound.EnsureFolder();System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(A75NotificationSound.Folder){UseShellExecute=true});}));buttons.Children.Add(MakeButton("Import audio…",Import));buttons.Children.Add(MakeButton("Refresh",RefreshSounds));body.Children.Add(buttons);
            body.Children.Add(Text("WAV, MP3, Ogg Vorbis, FLAC, AAC/M4A, WMA and AIFF. Files up to 10 MB; playback is limited to 10 seconds. Codec availability may vary by Windows installation.",11));
        }
        body.Children.Add(message);
    }
    private void RefreshSounds()
    {
        if(sounds is null)return;loading=true;
        try
        {
            sounds.Items.Clear();sounds.Items.Add(new SoundChoice("Built-in confirmation",""));sounds.Items.Add(new SoundChoice("Windows system sound",A75NotificationSound.WindowsFallback));
            foreach(var p in A75NotificationSound.Files())sounds.Items.Add(new SoundChoice(Path.GetFileName(p),p));
            var selected=sounds.Items.Cast<SoundChoice>().FirstOrDefault(c=>string.Equals(c.Path,prefs.A75SoundFile,StringComparison.OrdinalIgnoreCase));
            if(selected is null && !string.IsNullOrEmpty(prefs.A75SoundFile))
            {
                if(File.Exists(prefs.A75SoundFile)){selected=new SoundChoice(Path.GetFileName(prefs.A75SoundFile)+" (external)",prefs.A75SoundFile);sounds.Items.Add(selected);}
                else {prefs.A75SoundFile=A75NotificationSound.WindowsFallback;prefs.Save();selected=sounds.Items[1] as SoundChoice;Tell("Selected sound was removed. Using Windows sound.",true);}
            }
            sounds.SelectedItem=selected??sounds.Items[0];
        }
        catch(Exception ex){Tell(ex.Message,true);}
        finally{loading=false;}
    }
    private void Import()
    {
        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Audio files|*.wav;*.mp3;*.ogg;*.oga;*.flac;*.m4a;*.aac;*.wma;*.aiff;*.aif",CheckFileExists=true};
        if(dlg.ShowDialog(Window.GetWindow(this))!=true)return;
        A75NotificationSound.Validate(dlg.FileName);A75NotificationSound.EnsureFolder();
        string dest=Path.Combine(A75NotificationSound.Folder,Path.GetFileName(dlg.FileName));
        if(!string.Equals(Path.GetFullPath(dlg.FileName),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))
        {
            for(int i=2;File.Exists(dest);i++)dest=Path.Combine(A75NotificationSound.Folder,$"{Path.GetFileNameWithoutExtension(dlg.FileName)} ({i}){Path.GetExtension(dlg.FileName)}");
            File.Copy(dlg.FileName,dest);
        }
        prefs.A75SoundFile=dest;prefs.Save();RefreshSounds();Tell("Sound imported.");
    }
}
