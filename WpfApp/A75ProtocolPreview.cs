using Driver;
using System.IO;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using WpfApp.Components.KeyboardView;
using Button = System.Windows.Controls.Button;
using Panel = System.Windows.Controls.Panel;
using TextBox = System.Windows.Controls.TextBox;
using Slider = System.Windows.Controls.Slider;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Color = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using Brush = System.Windows.Media.Brush;
using FontFamily = System.Windows.Media.FontFamily;
using Keyboard = System.Windows.Input.Keyboard;
using ModifierKeys = System.Windows.Input.ModifierKeys;
using Mouse = System.Windows.Input.Mouse;
using MouseButtonState = System.Windows.Input.MouseButtonState;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace WpfApp;

// The visual editor has no transport or HID dependency. All operations are
// local edits on a private copy; export regenerates validated packet plans.
internal sealed partial class A75ProtocolPreview : System.Windows.Controls.UserControl
{
    private readonly A75Draft draft;
    private readonly Action<A75Draft>? save;
    private readonly bool globalLighting;
    private readonly Action<bool>? setLightingScope;
    private readonly Style buttonStyle;
    private readonly StackPanel content = new();
    private readonly TextBlock status = new(), detail = new(), selectionText = new(), profileHeading = Text("", 20, Ink, true);
    private readonly TextBox hex = new(){Style=null,Text="#FFFFFF",MaxLength=7,Width=105,VerticalContentAlignment=VerticalAlignment.Center};
    private readonly Border swatch = new(){Width=42,Height=34,CornerRadius=new CornerRadius(5)};
    private readonly Dictionary<int,Button> keyButtons = new();
    private readonly List<(int Value,Button Button)> layers = new(), effects = new(), palettes = new();
    private readonly System.Windows.Threading.DispatcherTimer previewTimer = new(){Interval=TimeSpan.FromMilliseconds(50)};
    private readonly System.Diagnostics.Stopwatch previewClock = new();
    private double previewPhase;
    private bool previewPaused;
    private Window? previewWindow;
    private Button previewPause=null!;
    private Border colourCard=null!;
    private TextBlock colourHeading=null!,colourNote=null!;
    private WrapPanel customSelection=null!,customEdit=null!;
    private readonly Dictionary<int,SolidColorBrush> previewBrushes=new();
    private readonly HashSet<int> selectedLeds = new();
    private readonly Slider brightness = new(){Style=null,Minimum=1,Maximum=10,IsMoveToPointEnabled=true,TickFrequency=1,IsSnapToTickEnabled=true,Width=205};
    private readonly Slider speed = new(){Style=null,Minimum=1,Maximum=10,IsMoveToPointEnabled=true,TickFrequency=1,IsSnapToTickEnabled=true,Width=205};
    private readonly TextBlock brightLabel=new(),speedLabel=new();
    private readonly Expander diagnostics = new(){Header=Text("Diagnostics",13,Muted),Foreground=Ink,IsExpanded=false,Visibility=Visibility.Collapsed};
    internal void CloseDiagnostics()
    {
        diagnostics.Visibility=Visibility.Collapsed;
        diagnostics.IsExpanded=false;
    }
    private void ToggleDiagnostics()
    {
        if(diagnostics.Visibility==Visibility.Visible) CloseDiagnostics();
        else { diagnostics.IsExpanded=true; diagnostics.Visibility=Visibility.Visible; }
    }
    private Button? hardwareApply;
    private Button remapTab=null!,lightTab=null!,applyColour=null!,selectAll=null!,clearSelection=null!,pickerButton=null!;
    private StackPanel targetPanel=null!, customPanel=null!, assignmentChoices=null!;
    private readonly List<(int Usage,Button Button)> fnTargets=new();
    private A75FnPermission fnPermission=A75FnPermission.Disabled;
    private StackPanel? fnOverridePanel;
    private bool lighting,ready;
    private A75Draft savedDraft;
    internal bool HasUnsavedChanges => !WpfApp.Profile.A75EditorState.SameDraft(draft,savedDraft);
    internal void SaveLocalChanges() => SaveDraft();
    internal void SelectPage(bool isLighting) { if (lighting != isLighting) ShowPage(isLighting); }
    internal void SetProfileName(string name) => profileHeading.Text = $"A75  /  {name}";
    private int layer=1,slot=43,ledAnchor=-1;
    private const double Unit=A75VisualLayout.KeyUnit, RowHeight=A75VisualLayout.RowHeight;
    private const double Inset=A75VisualLayout.Inset;
    private Action? cancelDrag;
    private static readonly string[] Effects=["Lighting off","Rotate Marquee","Always light","Spectrum","Breath","Light by press","Stars","Wave Spectrum","Center Surfing","Surfing down","Ripple","Glowing Fish","Colorful fountain","Traffic","Gluttonous Snake","Repeat Surfing","Surfing Cross","Laser Key","Random Fountain","Custom light"];
    private static readonly string[] PaletteNames=["Preset 0 (unknown)","Red","Green","Blue","Yellow","Magenta","Cyan","White"];
    private static SolidColorBrush B(int rgb)=>new(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    // Opaque equivalents of the main app's DdBgBase / DdSurface / DdKeyBg tokens.
    private static readonly Brush Ink=B(0xf2f2f2),Muted=B(0xaeb6bf),Accent=A75BoardChrome.Accent,Line=A75BoardChrome.Line,White=B(0xffffff),Soft=B(0x39284d),
        Base=B(0x0a1520),Surface=B(0x16212b),KeyBg=A75BoardChrome.Key,Board=A75BoardChrome.Board,InputBg=B(0x101923),Primary=B(0x6c419a),Edited=B(0x193b36),DarkInk=B(0x0a1520);
    private static Brush Contrast(int rgb)=>(((rgb>>16)&255)*299+((rgb>>8)&255)*587+(rgb&255)*114)>145000?DarkInk:White;
    private static string LayerName(int n)=>n switch{1=>"Default",2=>"Fn",_=>"Fn2"};
    private static string UsageName(int u)=>u switch
    {
        0x190=>"Volume +",0x191=>"Volume −",0x192=>"Mute",0x193=>"Play / Pause",0x194=>"Stop",0x195=>"Previous track",0x196=>"Next track",
        >=0x59 and <=0x61=>$"Num {u-0x58}",0x62=>"Num 0",0x63=>"Num .",0x53=>"Num Lock",0x54=>"Num /",0x55=>"Num *",0x56=>"Num -",0x57=>"Num +",0x58=>"Num Enter",_=>RemapDrawer.HidUsageLabel((byte)u)
    };
    private static TextBlock Text(string text,int size=13,Brush? fg=null,bool bold=false)=>new(){Style=null,Text=text,Foreground=fg??Ink,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
    private static void SetText(TextBlock t,string text,Brush? fg=null){t.Style=null;t.Text=text;t.Foreground=fg??Ink;t.TextWrapping=TextWrapping.Wrap;t.FontSize=13;}
    private static StackPanel Row()=>new(){Orientation=Orientation.Horizontal};
    private Button Btn(object label,Action action,bool primary=false)
    {
        var b=new Button{Style=buttonStyle,Content=label,Margin=new Thickness(0,0,7,6),MinHeight=34};
        if(primary)b.Style=(Style)FindResource("A75EditorPrimaryButton");
        b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(Window.GetWindow(this),ex.Message,"A75 editor");}};
        return b;
    }
    private static Border Card(UIElement child)=>new(){Child=child,Background=Surface,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(14),Margin=new Thickness(0,0,0,12)};
    private static void Heading(StackPanel p,string title,string? note=null){p.Children.Add(Text(title,17,Ink,true));if(note!=null){var t=Text(note,12,Muted);t.Margin=new Thickness(0,4,0,10);p.Children.Add(t);}}
    private static void Highlight(Button b,bool active){b.Background=active?Soft:KeyBg;b.Foreground=active?Accent:Ink;b.BorderBrush=active?Accent:Line;b.BorderThickness=new Thickness(active?2:1);}
    public A75ProtocolPreview(A75Draft? source=null,string profileName="Standalone draft",Action<A75Draft>? onSave=null,bool embedded=false,bool globalLighting=false,Action<bool>? setLightingScope=null)
    {
        this.globalLighting=globalLighting;this.setLightingScope=setLightingScope;
        draft=source?.Copy()??new A75Draft();savedDraft=draft.Copy();save=onSave;_=draft.BuildRemap();_=draft.BuildLighting();
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/A75EditorStyles.xaml",UriKind.Absolute)});
        buttonStyle=(Style)FindResource("A75EditorButton");
        
        Style=null;Background=Base;Foreground=Ink;FontFamily=new FontFamily("Segoe UI");
        var root=new DockPanel{Margin=new Thickness(18),LastChildFill=true};Content=root;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        SetProfileName(profileName);head.Children.Add(profileHeading);
        var note=Text(A75RgbTrial.Enabled ? "Original A75 · Save & apply stores settings and sends them when connected." : "OFFLINE DRAFT · Original A75 / 0x0027 · No USB writes. Save changes locally.",12,Muted);note.Margin=new Thickness(0,4,0,12);head.Children.Add(note);
        var tabs=Row();remapTab=Btn("Remap",()=>ShowPage(false));lightTab=Btn("Lighting",()=>ShowPage(true));remapTab.MinWidth=120;lightTab.MinWidth=120;tabs.Children.Add(remapTab);tabs.Children.Add(lightTab);if(!embedded)head.Children.Add(tabs);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var actions=new WrapPanel();
        if(A75RgbTrial.Enabled){hardwareApply=Btn("Save & apply",ApplyCurrentTab,true);actions.Children.Add(hardwareApply);}
        else if(save!=null)actions.Children.Add(Btn("Save changes",SaveDraft));
        if(!embedded)actions.Children.Add(Btn("Close",()=>Window.GetWindow(this)?.Close()));footer.Children.Add(actions);
        diagnostics.Collapsed+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,diagnostics)) CloseDiagnostics();};
        var diagnosticButton=Btn("ⓘ",ToggleDiagnostics);
        diagnosticButton.ToolTip="Advanced diagnostics and packet export";
        System.Windows.Automation.AutomationProperties.SetName(diagnosticButton,"Advanced diagnostics");
        diagnosticButton.MinWidth=34;actions.Children.Add(diagnosticButton);
        var tools=new WrapPanel();
        tools.Children.Add(Btn("Manual & firmware",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://drunkdeer.com/pages/downloads"){UseShellExecute=true})));
        tools.Children.Add(Btn("Open log folder",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",$"/select,\"{DebugLogger.LogPath}\""){UseShellExecute=true})));
        tools.Children.Add(Btn("Copy diagnostics",()=>{System.Windows.Clipboard.SetText(DiagnosticsReport.Build(null,null,null));SetText(status,"Diagnostics copied. Paste them into your bug report.",Muted);}));
        tools.Children.Add(Btn("Export packet plan JSON",Export));
        var identify=Btn("Identify keyboard",()=>SetText(status,A75RgbTrial.Detect(),Ink));
        identify.IsEnabled=A75RgbTrial.Enabled;identify.ToolTip="Read keyboard type and firmware; unavailable in offline mode.";tools.Children.Add(identify);
        var resetCaptured=Btn("Reset to captured defaults",UseCapturedSettings);
        resetCaptured.ToolTip="Restore this tab's captured settings locally. Save & apply is still required to send changes.";tools.Children.Add(resetCaptured);
        diagnostics.Content=tools;footer.Children.Add(diagnostics);
        SetText(status,"No reports sent.",Muted);footer.Children.Add(status);
        var scroll=new ScrollViewer{Style=null,Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};root.Children.Add(scroll);
        hex.Style=(Style)FindResource("A75EditorTextBox");hex.Foreground=Ink;hex.Background=InputBg;hex.BorderBrush=Line;hex.Padding=new Thickness(7);
        swatch.Background=B(0xffffff);swatch.BorderBrush=Line;swatch.BorderThickness=new Thickness(1);
        brightness.Style=speed.Style=(Style)FindResource("A75EditorSlider");brightness.Value=draft.DisplayBrightness();speed.Value=A75SliderScale.SpeedToDisplay(draft.Speed);
        brightness.ValueChanged+=(_,_)=>{if(ready){draft.SetDisplayBrightness((int)brightness.Value);Dirty();Refresh();}};
        speed.ValueChanged+=(_,_)=>{if(ready){draft.Speed=A75SliderScale.SpeedToWire((int)speed.Value);Dirty();Refresh();}};
        hex.TextChanged+=(_,_)=>{if(TryRgb(out int v))swatch.Background=B(v);};
        
        previewTimer.Tick+=(_,_)=>
        {
            if(!ShouldAnimate()){UpdatePreviewTimer();return;}
            previewPhase+=Math.Min(previewClock.Elapsed.TotalSeconds,.2)*A75LightingPreview.CyclesPerSecond(draft.Mode,draft.Speed);
            previewClock.Restart();RenderLightingFrame();
        };
        Loaded+=(_,_)=>
        {
            if(previewWindow!=null)previewWindow.StateChanged-=OnPreviewWindowStateChanged;
            previewWindow=Window.GetWindow(this);
            if(previewWindow!=null)previewWindow.StateChanged+=OnPreviewWindowStateChanged;
            UpdatePreviewTimer();
        };
        Unloaded+=(_,_)=>
        {
            StopPreviewTimer();
            if(previewWindow!=null)previewWindow.StateChanged-=OnPreviewWindowStateChanged;
            previewWindow=null;
        };
        IsVisibleChanged+=(_,_)=>UpdatePreviewTimer();
        Loaded+=(_,_)=>{WpfApp.Macros.A75MacroStore.Changed-=OnMacroLibraryChanged;WpfApp.Macros.A75MacroStore.Changed+=OnMacroLibraryChanged;};
        Unloaded+=(_,_)=>WpfApp.Macros.A75MacroStore.Changed-=OnMacroLibraryChanged;
        ready=true;ShowPage(globalLighting);
    }
    private void UseCapturedSettings()
    {
        if(!lighting)
        {
            if(MessageBox.Show(Window.GetWindow(this),"Restore the captured remap baseline on all three layers? This removes local remap overrides. No USB reports are sent until Save & apply.","Reset remap",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            draft.Remaps.Clear();Dirty();Refresh();SetText(status,"Captured remap baseline restored locally. No USB writes.",Muted);return;
        }
        var d=A75RgbTrial.CapturedSettings(draft);ready=false;draft.Speed=d.Speed;draft.Brightness=d.Brightness;draft.BrightnessUiLevel=null;draft.Palette=d.Palette;speed.Value=A75SliderScale.SpeedToDisplay(d.Speed);brightness.Value=draft.DisplayBrightness();ready=true;Dirty();Refresh();SetText(status,"Captured defaults restored locally. No USB writes. This reset is optional.",Muted);
    }
    private void ApplyCurrentTab()
    {
        if(A75Safety.ObservePresence()==A75Safety.Presence.Missing){SaveDraft(); (Window.GetWindow(this) as MainWindow)?.ShowEditorBanner("Saved locally · no keyboard transmission");return;}
        if(lighting){ApplyRgbTrial();return;}
        A75RgbTrial.ValidateRemapDraft(draft,fnPermission);
        var risks=A75FnPermissions.DraftRisks(draft);
        string extra=draft.HasAdditionalFnAssignments ? "\n\nAdditional Fn/Fn2 assignments are experimental; they may behave as tap/hold keys or trigger internal shortcuts. Original special keys remain protected." : "";
        if(risks.Length>0)extra+="\n\nDANGEROUS ASSIGNMENTS:\n"+string.Join("\n\n",risks);
        if(draft.HasAdditionalFnAssignments && MessageBox.Show(Window.GetWindow(this),"Replace all three hardware key layers with the captured baseline plus this local draft? Existing hardware-only remaps will be overwritten. Close the official driver, keep a backup keyboard available, and stop typing during the write. No automatic retries."+extra,"Confirm additional Fn/Fn2 assignments",System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Warning,System.Windows.MessageBoxResult.No)!=System.Windows.MessageBoxResult.Yes)return;
        try{A75RgbTrial.ApplyRemap(draft,fnPermission);WpfApp.Macros.A75MacroRuntime.Current?.Activate(draft);}
        catch{WpfApp.Macros.A75MacroRuntime.Current?.Deactivate();throw;}
        SaveDraft();SetText(status,"Remap saved and sent.",Ink);(Window.GetWindow(this) as MainWindow)?.ShowEditorBanner("Remap saved and sent");
    }
    private void ApplyRgbTrial()
    {
        if(!lighting||!A75RgbTrial.Enabled)return;
        // The captured RGB commands are validated and firmware-gated by Apply.
        // No routine lighting confirmation or observation dialog is required.
        A75RgbTrial.Apply(draft);SaveDraft();SetText(status,"Lighting saved and sent.",Ink);(Window.GetWindow(this) as MainWindow)?.ShowEditorBanner("Lighting saved and sent");
    }
    private void Dirty(){SetText(status,HasUnsavedChanges?"Unsaved local changes · no reports sent.":"No unsaved changes.",Muted);}
    private void SaveDraft(){_=draft.BuildRemap();_=draft.BuildLighting();save?.Invoke(draft.Copy());savedDraft=draft.Copy();SetText(status,globalLighting?"Saved global lighting. No keyboard transmission.":"Saved to local profile. No keyboard transmission.",Muted);}
    private void Export(){var dlg=new Microsoft.Win32.SaveFileDialog{FileName="A75-offline-draft.json",Filter="JSON (*.json)|*.json"};if(dlg.ShowDialog(Window.GetWindow(this))==true){File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(new{format="a75-offline-plan-v2",firmware="0x0027",reportId=4,remap=draft.BuildRemap().Snapshot().Select(x=>Convert.ToHexString(x)).ToArray(),lighting=draft.BuildLighting().Select(x=>Convert.ToHexString(x)).ToArray(),draft},new JsonSerializerOptions{WriteIndented=true}));SetText(status,HasUnsavedChanges?"Exported offline plan · unsaved local changes · no reports sent.":"Exported offline plan. No reports sent.",Muted);}}
    private bool TryRgb(out int v){string h=hex.Text.Trim().TrimStart('#');v=0;return h.Length==6&&int.TryParse(h,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out v);}
    private void ShowPage(bool isLighting)
    {
        StopPreviewTimer();CloseDiagnostics();cancelDrag?.Invoke();cancelDrag=null;lighting=isLighting;if(hardwareApply!=null)hardwareApply.Visibility=Visibility.Visible;content.Children.Clear();keyButtons.Clear();previewBrushes.Clear();layers.Clear();effects.Clear();palettes.Clear();fnTargets.Clear();
        // Reparent shared controls safely when switching pages.
        foreach(var item in new FrameworkElement[]{detail,selectionText,hex,swatch,brightness,speed,brightLabel,speedLabel})
            if(item.Parent is Panel p)p.Children.Remove(item);
        Highlight(remapTab,!lighting);Highlight(lightTab,lighting);
        if(lighting)BuildLightingPage();else BuildRemapPage();
        Refresh();
    }
    private void OnPreviewWindowStateChanged(object? sender,EventArgs e)=>UpdatePreviewTimer();
    private bool ShouldAnimate()=>ready&&lighting&&IsLoaded&&IsVisible&&previewWindow?.WindowState!=WindowState.Minimized&&!previewPaused&&A75LightingPreview.IsAnimated(draft.Mode);
    private void StopPreviewTimer(){previewTimer.Stop();previewClock.Reset();}
    private void UpdatePreviewTimer()
    {
        if(!ShouldAnimate()){StopPreviewTimer();return;}
        if(!previewTimer.IsEnabled){previewClock.Restart();previewTimer.Start();}
    }
    private void RenderLightingFrame()
    {
        if(!lighting)return;
        foreach(var k in A75VisualLayout.Keys)
        {
            if(!keyButtons.TryGetValue(k.LedSlot,out var b))continue;
            int rgb=A75LightingPreview.Sample(draft,k,previewPhase);
            if(rgb==0){b.Background=KeyBg;b.Foreground=Ink;continue;}
            var colour=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            if(!previewBrushes.TryGetValue(k.LedSlot,out var brush)){brush=new SolidColorBrush(colour);previewBrushes.Add(k.LedSlot,brush);}
            else if(brush.IsFrozen){brush=new SolidColorBrush(colour);previewBrushes[k.LedSlot]=brush;}
            else if(brush.Color!=colour)brush.Color=colour;
            if(!ReferenceEquals(b.Background,brush))b.Background=brush;
            b.Foreground=Contrast(rgb);
        }
    }
    private Viewbox KeyboardView()
    {
        var canvas=A75BoardChrome.CreateCanvas();
        foreach(var k in A75VisualLayout.Keys)
        {
            int id=lighting?k.LedSlot:k.RemapSlot;
            var b=Btn(k.Label,()=>ChooseKey(k));b.Padding=new Thickness(1);b.FontSize=13;
            A75BoardChrome.Position(b,k);canvas.Children.Add(b);keyButtons.Add(id,b);
        }
        A75BoardChrome.AddKnob(canvas);
        if(lighting)AttachLightingSelection(canvas);
        return new Viewbox{Child=canvas,Stretch=System.Windows.Media.Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center};
    }
    // Mouse capture belongs to the canvas, not the individual key. This makes
    // a marquee work across key gaps, in either direction, and at any Viewbox scale.
    private void AttachLightingSelection(Canvas canvas)
    {
        var marquee=new Rectangle{Fill=B(0x9b72cf),Stroke=Accent,StrokeThickness=1.5,
            Opacity=.35,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        Panel.SetZIndex(marquee,100);canvas.Children.Add(marquee);
        bool tracking=false,dragged=false,additive=false,shift=false;
        Point origin=default;int? startSlot=null;var initial=new HashSet<int>();
        void Update(Point p)
        {
            if(!dragged && (Math.Abs(p.X-origin.X)>=SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(p.Y-origin.Y)>=SystemParameters.MinimumVerticalDragDistance))dragged=true;
            if(!dragged)return;
            Canvas.SetLeft(marquee,Math.Min(origin.X,p.X));Canvas.SetTop(marquee,Math.Min(origin.Y,p.Y));
            marquee.Width=Math.Abs(p.X-origin.X);marquee.Height=Math.Abs(p.Y-origin.Y);marquee.Visibility=Visibility.Visible;
            var hits=A75VisualLayout.LedSlotsInRectangle(origin.X,origin.Y,p.X,p.Y);
            var next=additive?new HashSet<int>(initial):new HashSet<int>();next.UnionWith(hits);
            if(!selectedLeds.SetEquals(next)){selectedLeds.Clear();selectedLeds.UnionWith(next);RefreshLightingSelection();}
        }
        void Finish(bool cancel)
        {
            if(!tracking)return;
            tracking=false;marquee.Visibility=Visibility.Collapsed;
            if(cancel){selectedLeds.Clear();selectedLeds.UnionWith(initial);RefreshLightingSelection();}
            if(Mouse.Captured==canvas)canvas.ReleaseMouseCapture();
        }
        cancelDrag=()=>Finish(true);
        canvas.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            if(draft.Mode!=19||!lighting||tracking)return;
            origin=e.GetPosition(canvas);initial=new(selectedLeds);
            shift=(Keyboard.Modifiers&ModifierKeys.Shift)!=0;
            additive=shift||(Keyboard.Modifiers&ModifierKeys.Control)!=0;
            var hits=A75VisualLayout.LedSlotsInRectangle(origin.X,origin.Y,origin.X,origin.Y);
            startSlot=hits.Length==0?null:hits[0];
            dragged=false;
            if(!canvas.CaptureMouse())return;
            tracking=true;e.Handled=true;
        };
        canvas.PreviewMouseMove+=(_,e)=>
        {
            if(!tracking)return;
            if(e.LeftButton!=MouseButtonState.Pressed){Finish(true);return;}
            Update(e.GetPosition(canvas));e.Handled=true;
        };
        canvas.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if(!tracking)return;Update(e.GetPosition(canvas));
            bool wasDrag=dragged;Finish(false);e.Handled=true;
            if(wasDrag){ledAnchor=startSlot??-1;RefreshLightingSelection();}
            else if(startSlot is int id)ToggleLed(id,shift);
            else if(!additive){selectedLeds.Clear();ledAnchor=-1;RefreshLightingSelection();}
        };
        canvas.LostMouseCapture+=(_,_)=>Finish(true);
        canvas.Unloaded+=(_,_)=>Finish(true);
    }
    private void ToggleLed(int id,bool shift)
    {
        if(shift&&ledAnchor>=0)
        {
            var order=A75VisualLayout.Keys.Select(x=>x.LedSlot).ToArray();int a=Array.IndexOf(order,ledAnchor),b=Array.IndexOf(order,id);
            if(a>=0&&b>=0)for(int i=Math.Min(a,b);i<=Math.Max(a,b);i++)selectedLeds.Add(order[i]);
        }
        else{if(!selectedLeds.Add(id))selectedLeds.Remove(id);ledAnchor=id;}
        RefreshLightingSelection();
    }
    private void RefreshLightingSelection()
    {
        if(!lighting||draft.Mode!=19)return;
        foreach(var (id,b) in keyButtons){bool selected=selectedLeds.Contains(id);b.BorderBrush=selected?Accent:Line;b.BorderThickness=new Thickness(selected?3:1);}
        SetText(selectionText,$"{selectedLeds.Count} of 82 keys selected. {draft.Colors.Count} saved colour entries in draft.",Muted);
    }
    private void ChooseKey(A75VisualKey k)
    {
        if(lighting){if(draft.Mode==19)ToggleLed(k.LedSlot,(Keyboard.Modifiers&ModifierKeys.Shift)!=0);}
        else{slot=k.RemapSlot;Refresh();}
    }
    private void BuildRemapPage()
    {
        var panel=new StackPanel();Heading(panel,"Select the key to adjust","Choose a layer, click a physical key, then click its new function below. Apply replaces all three layers. Additional physical Fn/Fn2 destinations are off by default. Existing Fn and Fn2 layers can still be edited.");
        var row=Row();for(int n=1;n<=3;n++){int v=n;var b=Btn(LayerName(n),()=>{layer=v;Refresh();});b.MinWidth=95;layers.Add((v,b));row.Children.Add(b);}panel.Children.Add(row);
        panel.Children.Add(KeyboardView());detail.Margin=new Thickness(0,10,0,0);panel.Children.Add(detail);content.Children.Add(Card(panel));
        targetPanel=new StackPanel();Heading(targetPanel,"Assign a function","Clicking a destination changes the local draft immediately. Number-row keys and numpad keys are separate.");
        // Permissions are per editor instance, never serialized or inherited by another profile.
        var permissions=new StackPanel();
        var allow=new System.Windows.Controls.CheckBox{Style=null,Foreground=Ink,Content="Allow additional Fn/Fn2 assignments (experimental)",IsChecked=fnPermission!=A75FnPermission.Disabled,Margin=new Thickness(0,0,0,8)};
        permissions.Children.Add(allow);
        fnOverridePanel=new StackPanel{Margin=new Thickness(20,0,0,10),Visibility=fnPermission==A75FnPermission.Disabled?Visibility.Collapsed:Visibility.Visible};
        var overrideRow=new WrapPanel();
        var force=new System.Windows.Controls.CheckBox{Style=null,Foreground=Ink,Content="Allow known risky Fn/Fn2 assignments",IsChecked=fnPermission==A75FnPermission.OverrideKnownRisks,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,4)};
        overrideRow.Children.Add(force);
        var riskInfo=Btn("ⓘ",()=>MessageBox.Show(Window.GetWindow(this),A75FnPermissions.RiskList(),"Known A75 shortcut conflicts",MessageBoxButton.OK,MessageBoxImage.Information));
        riskInfo.ToolTip="List documented and suspected shortcut conflicts";
        System.Windows.Automation.AutomationProperties.SetName(riskInfo,"Known risky Fn/Fn2 assignments");
        overrideRow.Children.Add(riskInfo);fnOverridePanel.Children.Add(overrideRow);
        fnOverridePanel.Children.Add(Text("Warning: these assignments may reset the keyboard, change USB identity, or alter lighting. Each known conflict requires confirmation. Unknown firmware behavior is possible even with guarded assignments.",12,B(0xeab75d)));
        permissions.Children.Add(fnOverridePanel);
        targetPanel.Children.Add(permissions);
        allow.Checked+=(_,_)=>{fnPermission=A75FnPermission.Guarded;fnOverridePanel.Visibility=Visibility.Visible;Refresh();};
        allow.Unchecked+=(_,_)=>{fnPermission=A75FnPermission.Disabled;force.IsChecked=false;fnOverridePanel.Visibility=Visibility.Collapsed;Refresh();};
        force.Checked+=(_,_)=>{if(allow.IsChecked==true){fnPermission=A75FnPermission.OverrideKnownRisks;Refresh();}};
        force.Unchecked+=(_,_)=>{fnPermission=allow.IsChecked==true?A75FnPermission.Guarded:A75FnPermission.Disabled;Refresh();};
        assignmentChoices=new StackPanel();
        var dest=new StackPanel();
        // Standard keyboard destinations are presented in physical QWERTY order.
        var destCanvas=new Canvas{Width=A75VisualLayout.Width*Unit+2*Inset,Height=6*RowHeight+2*Inset,Background=Board};
        foreach(var k in A75VisualLayout.Keys)
        {
            int usage=A75CapturedProtocol.DestinationUsage(k.RemapSlot);
            bool valid=A75CapturedProtocol.IsSupportedHidUsage(usage);
            var b=Btn(k.Label,()=>Assign(usage));b.Margin=new Thickness(0);b.Padding=new Thickness(1);b.Width=k.Width*Unit-A75VisualLayout.KeyGapX;b.Height=RowHeight-A75VisualLayout.KeyGapY;b.IsEnabled=valid;if(usage is -2 or -3)fnTargets.Add((usage,b));System.Windows.Controls.ToolTipService.SetShowOnDisabled(b,true);b.ToolTip=usage is -2 or -3?"Additional Fn/Fn2 assignments are experimental and require opt-in.":valid?$"{UsageName(usage)} · HID 0x{usage:X2}":"Special destination not yet supported";
            Canvas.SetLeft(b,Inset+k.X*Unit);Canvas.SetTop(b,Inset+k.Row*RowHeight);destCanvas.Children.Add(b);
        }
        dest.Children.Add(new Viewbox{Child=destCanvas,Stretch=System.Windows.Media.Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=780});
        // The supplemental destinations are arranged as familiar key clusters,
        // rather than a single wrapping list of unrelated buttons.
        var extra=new StackPanel();
        extra.Children.Add(DestinationGroup("Function row",[[0x29,..Enumerable.Range(0x3a,12)]],52));
        var largeClusters=new WrapPanel();
        largeClusters.Children.Add(DestinationGroup("Navigation & system",[[0x46,0x48,0x65],[0x49,0x4a,0x4b],[0x4c,0x4d,0x4e]],78));
        largeClusters.Children.Add(DestinationGroup("Arrow keys",[[0,0x52,0],[0x50,0x51,0x4f]],52));
        largeClusters.Children.Add(DestinationGroup("Editing",[[0x2b,0x2a],[0x39,0x28],[0x2c,0]],100));
        largeClusters.Children.Add(DestinationGroup("International",[[0x32],[0x64]],116));
        extra.Children.Add(largeClusters);
        var modifiers=new WrapPanel();
        modifiers.Children.Add(DestinationGroup("Left modifiers",[[0xe0,0xe3,0xe2],[0xe1,0,0]],82));
        modifiers.Children.Add(DestinationGroup("Right modifiers",[[0xe6,0xe4],[0xe5,0]],82));
        modifiers.Children.Add(DestinationGroup("Layer keys",[[-2,-3]],82));
        modifiers.Children.Add(DestinationGroup("Lock key",[[0x47]],90));
        var numPanel=new StackPanel();var numTitle=Text("Numpad — separate HID usages from the number row",14,Ink,true);numTitle.Margin=new Thickness(0,8,0,5);numPanel.Children.Add(numTitle);
        var num=new Grid{HorizontalAlignment=HorizontalAlignment.Left};for(int i=0;i<4;i++)num.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(90)});for(int i=0;i<5;i++)num.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        int[][] rows=[[0x53,0x54,0x55,0x56],[0x5f,0x60,0x61,0x57],[0x5c,0x5d,0x5e],[0x59,0x5a,0x5b,0x58],[0x62,0x63]];
        for(int r=0;r<rows.Length;r++)for(int c=0;c<rows[r].Length;c++){int u=rows[r][c];int col=r==4&&c==1?2:c;var b=Btn(u==0x53?"Num Lock":UsageName(u).Replace("Num ",""),()=>Assign(u));b.Padding=new Thickness(4,7,4,7);if(u==0x53)b.FontSize=12;b.ToolTip=$"{UsageName(u)} · HID 0x{u:X2}";Grid.SetRow(b,r);Grid.SetColumn(b,col);if(r==4&&c==0)Grid.SetColumnSpan(b,2);if(r==1&&c==3||r==3&&c==3)Grid.SetRowSpan(b,2);num.Children.Add(b);}numPanel.Children.Add(num);
        var media=new WrapPanel();
        media.Children.Add(DestinationGroup("Volume",[[0x191,0x192,0x190]],108));
        media.Children.Add(DestinationGroup("Playback",[[0x195,0x193,0x194,0x196]],108));
        var categories=new WrapPanel{Margin=new Thickness(0,12,0,0)};
        var categoryBody=new StackPanel();
        var pages=new[]{("Keyboard",(UIElement)dest),("Numpad",(UIElement)numPanel),("Large keys",(UIElement)extra),("Modifiers",(UIElement)modifiers),("Multimedia",(UIElement)media),("Macro",BuildMacroPage())};
        var categoryButtons=new List<Button>();
        void SelectCategory(int index)
        {
            remapCategory=index;categoryBody.Children.Clear();categoryBody.Children.Add(pages[index].Item2);
            for(int i=0;i<categoryButtons.Count;i++)
            {
                var b=categoryButtons[i];bool active=i==index;
                b.Background=active?Primary:Surface;b.Foreground=active?White:Muted;
                b.BorderBrush=active?Accent:Line;b.BorderThickness=new Thickness(1);
            }
        }
        for(int i=0;i<pages.Length;i++)
        {
            int n=i;var b=Btn(pages[i].Item1,()=>SelectCategory(n));b.FontWeight=FontWeights.SemiBold;b.Padding=new Thickness(14,8,14,8);categoryButtons.Add(b);categories.Children.Add(b);
        }
        assignmentChoices.Children.Add(categories);
        assignmentChoices.Children.Add(new Border{Child=categoryBody,Background=Board,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Margin=new Thickness(0,0,0,12)});
        targetPanel.Children.Add(assignmentChoices);SelectCategory(Math.Clamp(remapCategory,0,pages.Length-1));
        var reset=new WrapPanel();reset.Children.Add(Btn("Restore selected key",()=>{if(A75RgbTrial.CanEditRemap(layer,slot)){A75MacroAssignments.Remove(draft,layer*128+slot);draft.Remaps.Remove(layer*128+slot);Dirty();Refresh();}else SetText(status,"Selected key is protected; nothing to restore.",Muted);}));reset.Children.Add(Btn("Restore this layer",()=>{foreach(int i in draft.Remaps.Keys.Where(k=>k/128==layer).ToArray()){draft.MacroBindings.Remove(i);draft.Remaps.Remove(i);}Dirty();Refresh();}));reset.Children.Add(Btn("Remove additional Fn/Fn2 assignments",()=>{
            int count=draft.RemoveAdditionalFnAssignments();if(count>0){Dirty();Refresh();}
            SetText(status,$"Removed {count} additional Fn/Fn2 assignments locally. Save & apply to keep this cleanup. No USB writes.",Muted);
        }));targetPanel.Children.Add(reset);content.Children.Add(Card(targetPanel));
    }
    private FrameworkElement DestinationGroup(string title,int[][] rows,double width)
    {
        var group=new StackPanel{Margin=new Thickness(0,0,14,12)};
        var heading=Text(title.ToUpperInvariant(),11,Muted,true);heading.Margin=new Thickness(0,0,0,7);group.Children.Add(heading);
        var grid=new Grid{HorizontalAlignment=HorizontalAlignment.Left};
        for(int c=0;c<rows.Max(r=>r.Length);c++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width)});
        for(int r=0;r<rows.Length;r++)grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(47)});
        for(int r=0;r<rows.Length;r++)for(int c=0;c<rows[r].Length;c++)
        {
            int v=rows[r][c];if(v==0)continue;
            var label=v switch{-2=>"Fn",-3=>"Fn2",0x47=>"Scroll Lock",0x32=>"Non-US #",0x64=>"ISO \\ / |",0x65=>"App / Menu",_=>UsageName(v)};
            var b=Btn(label,()=>Assign(v));b.Margin=new Thickness(0,0,5,5);b.Padding=new Thickness(3);b.FontSize=12;b.FontWeight=FontWeights.Medium;
            b.Background=KeyBg;b.BorderBrush=Line;
            if(v is -2 or -3){b.IsEnabled=false;fnTargets.Add((v,b));System.Windows.Controls.ToolTipService.SetShowOnDisabled(b,true);}
            else b.ToolTip=A75CapturedProtocol.IsSupportedMediaUsage(v)?"Native multimedia key":$"{UsageName(v)} · Keyboard HID 0x{v:X2}";
            Grid.SetRow(b,r);Grid.SetColumn(b,c);grid.Children.Add(b);
        }
        group.Children.Add(new Viewbox{Child=grid,Stretch=System.Windows.Media.Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
        return group;
    }
    private void Assign(int usage)
    {
        if(!A75RgbTrial.CanEditRemap(layer,slot))throw new InvalidOperationException("This physical key or firmware shortcut is protected.");
        if(usage is -2 or -3)
        {
            if(!A75FnPermissions.CanAssign(layer,slot,usage,fnPermission))throw new InvalidOperationException("This additional Fn/Fn2 assignment is not permitted by the current settings.");
            string? risk=A75FnPermissions.RiskReason(slot,usage);
            if(risk!=null && MessageBox.Show(Window.GetWindow(this),risk+"\n\nForce this assignment into the local draft? No hardware write occurs until Save & apply.","Risky Fn/Fn2 assignment",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        }
        int id=layer*128+slot;A75MacroAssignments.Remove(draft,id);if(usage==-1)draft.Remaps.Remove(id);else draft.Remaps[id]=usage;Dirty();Refresh();
    }
    private void BuildLightingPage()
    {
        if(setLightingScope!=null)
        {
            var scope=new StackPanel();Heading(scope,"Lighting scope",globalLighting
                ? "Global: profile switches leave lighting alone. Save & apply here to set the shared lighting."
                : "Profile-specific: automatic switches send saved lighting only when it differs. Save & apply before switching.");
            var choices=Row();var local=Btn("Profile-specific",()=>setLightingScope(false));var shared=Btn("Global",()=>setLightingScope(true));
            Highlight(local,!globalLighting);Highlight(shared,globalLighting);choices.Children.Add(local);choices.Children.Add(shared);scope.Children.Add(choices);content.Children.Add(Card(scope));
        }
        var panel=new StackPanel();Heading(panel,"Lighting preview","Local simulation · actual firmware patterns and timing may differ.");panel.Children.Add(KeyboardView());selectionText.Margin=new Thickness(0,10,0,0);panel.Children.Add(selectionText);
        previewPause=Btn(previewPaused?"Resume preview":"Pause preview",()=>{previewPaused=!previewPaused;previewPause.Content=previewPaused?"Resume preview":"Pause preview";UpdatePreviewTimer();});previewPause.HorizontalAlignment=HorizontalAlignment.Left;previewPause.Margin=new Thickness(0,8,0,0);panel.Children.Add(previewPause);content.Children.Add(Card(panel));
        var settings=new StackPanel();Heading(settings,"Lighting effects");var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=5};
        // Match the official driver's visual order, not the wire code order.
        foreach(int n in new[]{0,19,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18}){int v=n;var b=Btn(Effects[n],()=>{if(draft.Mode!=v){draft.Mode=v;previewPhase=0;previewClock.Restart();}Dirty();Refresh();});b.FontSize=12;b.Content=Text(Effects[n],12);effects.Add((v,b));grid.Children.Add(b);}settings.Children.Add(grid);
        var sl=new WrapPanel();var bp=new StackPanel{Margin=new Thickness(0,8,24,8)};bp.Children.Add(brightLabel);bp.Children.Add(brightness);sl.Children.Add(bp);var sp=new StackPanel{Margin=new Thickness(0,8,0,8)};sp.Children.Add(speedLabel);sp.Children.Add(speed);sl.Children.Add(sp);settings.Children.Add(sl);settings.Children.Add(Text("Brightness has nine physical levels: 5 and 6 are equivalent. Speed has ten distinct levels.",12,Muted));
        content.Children.Add(Card(settings));
        customPanel=new StackPanel();colourHeading=Text("Colour",17,Ink,true);customPanel.Children.Add(colourHeading);
        colourNote=Text("",12,Muted);colourNote.Margin=new Thickness(0,4,0,10);customPanel.Children.Add(colourNote);
        customSelection=new WrapPanel();selectAll=Btn("Select all 82 keys",()=>{selectedLeds.UnionWith(A75LightingProtocol.Slots());Refresh();});clearSelection=Btn("Clear selection",()=>{selectedLeds.Clear();ledAnchor=-1;Refresh();});customSelection.Children.Add(selectAll);customSelection.Children.Add(clearSelection);customPanel.Children.Add(customSelection);
        var colors=new WrapPanel();for(int i=1;i<PaletteNames.Length;i++)
        {
            int index=i,rgb=A75LightingPreview.PaletteRgb(i);
            var b=Btn(PaletteNames[i],()=>{if(draft.Mode==2){draft.Palette=index;Dirty();Refresh();}else if(draft.Mode==19){hex.Text=$"#{rgb:X6}";ApplyColour();}});
            palettes.Add((index,b));colors.Children.Add(b);
        }
        customPanel.Children.Add(colors);
        customEdit=new WrapPanel();hex.Margin=new Thickness(0,0,7,6);swatch.Margin=new Thickness(0,0,7,6);customEdit.Children.Add(hex);customEdit.Children.Add(swatch);
        pickerButton=Btn("Open colour picker",()=>{using var picker=new System.Windows.Forms.ColorDialog{FullOpen=true};if(TryRgb(out int v))picker.Color=System.Drawing.Color.FromArgb((v>>16)&255,(v>>8)&255,v&255);if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)hex.Text=$"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";});customEdit.Children.Add(pickerButton);
        applyColour=Btn("Apply colour to selected keys",ApplyColour,true);customEdit.Children.Add(applyColour);customPanel.Children.Add(customEdit);colourCard=Card(customPanel);content.Children.Add(colourCard);
    }
    private void ApplyColour(){if(draft.Mode!=19)throw new InvalidOperationException("Select Custom light first.");if(!TryRgb(out int v))throw new ArgumentException("Enter exactly six hexadecimal digits.");if(selectedLeds.Count==0)throw new InvalidOperationException("Click at least one key on the keyboard.");foreach(int s in selectedLeds)draft.Colors[s]=v;Dirty();Refresh();}
    private static string EntryName(byte[] entry)
    {
        if(entry.All(x=>x==0))return "Captured / inherit";
        if(entry[1]==0xff)return "Fn";if(entry[1]==0xfe)return "Fn2";
        int usage=A75CapturedProtocol.EntryUsage(entry);if(usage>=0)return UsageName(usage);
        return "Captured special";
    }
    private void Refresh()
    {
        if(!ready)return;var remap=draft.BuildRemap();_=draft.BuildLighting();
        foreach(var k in A75VisualLayout.Keys)
        {
            if(lighting)
            {
                var b=keyButtons[k.LedSlot];bool customMode=draft.Mode==19,selected=selectedLeds.Contains(k.LedSlot);
                b.Content=k.Label;
                b.BorderBrush=selected&&customMode?Accent:Line;b.BorderThickness=new Thickness(selected&&customMode?3:1);
                // Preset caps are display-only, but must not use the disabled style's 50% opacity.
                b.IsEnabled=true;b.IsHitTestVisible=customMode;b.Focusable=customMode;b.IsTabStop=customMode;
                b.ToolTip=customMode?$"{k.Label} · LED 0x{k.LedSlot+128:X2} · #{draft.Colors.GetValueOrDefault(k.LedSlot):X6}":null;
            }
            else
            {
                var b=keyButtons[k.RemapSlot];bool editable=A75RgbTrial.CanEditRemap(layer,k.RemapSlot);bool edited=draft.Remaps.ContainsKey(layer*128+k.RemapSlot);var entry=remap.Entry(layer,k.RemapSlot);
                string current=draft.MacroBindings.TryGetValue(layer*128+k.RemapSlot,out var macroBinding)?"Macro: "+(WpfApp.Macros.A75MacroStore.Find(macroBinding.MacroId)?.Name??"Deleted"):EntryName(entry);string caption=layer==1&&!edited?k.Label:current=="Captured / inherit"?"—":current=="Captured special"?"Special":current;
                var labels=new StackPanel();var first=Text(k.Label,12,Ink,true);first.TextAlignment=TextAlignment.Center;labels.Children.Add(first);if(caption!=k.Label){var second=Text(caption,10,Muted);second.TextAlignment=TextAlignment.Center;labels.Children.Add(second);}b.Content=labels;
                b.Background=edited?Edited:KeyBg;b.Foreground=Ink;b.BorderBrush=k.RemapSlot==slot?Accent:Line;b.BorderThickness=new Thickness(k.RemapSlot==slot?3:1);b.ToolTip=$"{k.Label} · {current} · slot {k.RemapSlot:X2}"+(editable?"":" · protected");
            }
        }
        if(lighting)
        {
            foreach(var (v,b) in effects)Highlight(b,v==draft.Mode);
            bool custom=draft.Mode==19,off=draft.Mode==0,still=draft.Mode==2;
            foreach(var (v,b) in palettes)
            {
                int rgb=A75LightingPreview.PaletteRgb(v);bool chosen=still&&v==draft.Palette;
                b.Background=B(rgb);b.Foreground=Contrast(rgb);b.BorderBrush=chosen?Accent:Line;b.BorderThickness=new Thickness(chosen?3:1);
                b.ToolTip=still?$"Set Always light to {PaletteNames[v]}":$"Apply #{rgb:X6} to selected keys";
            }
            brightness.IsEnabled=!custom&&!off;speed.IsEnabled=!custom&&!off&&!still;
            colourCard.Visibility=custom||still?Visibility.Visible:Visibility.Collapsed;
            colourHeading.Text=custom?"Custom per-key colour":"Colour";
            colourNote.Text=custom?"Click or drag to select keys; Ctrl/Shift-drag adds, Shift-click selects a range. Unassigned/off LEDs are black. Custom brightness 10 / speed 7 are fixed.":"Choose a colour for the whole keyboard. Always light supports the seven captured firmware colours.";
            customSelection.Visibility=customEdit.Visibility=custom?Visibility.Visible:Visibility.Collapsed;
            previewPause.Visibility=A75LightingPreview.IsAnimated(draft.Mode)?Visibility.Visible:Visibility.Collapsed;
            // Show actual effective wire values without overwriting saved slider preferences.
            ready=false;
            try { brightness.Value=custom||off?10:draft.DisplayBrightness();speed.Value=A75SliderScale.SpeedToDisplay(draft.EffectiveSpeed()); }
            finally { ready=true; }
            SetText(brightLabel,off?"Brightness — off":custom?"Brightness  10 / 10 (fixed)":$"Brightness  {draft.DisplayBrightness()} / 10");
            SetText(speedLabel,off||still?"Speed — not applicable":custom?"Speed  7 / 10 (fixed)":$"Speed  {draft.Speed+1} / 10");
            SetText(selectionText,custom?$"{selectedLeds.Count} of 82 keys selected. {draft.Colors.Count} saved colour entries in draft.":still?"Always light · choose a colour below.":off?"Lighting off.":$"{Effects[draft.Mode]} · simulated preview{(draft.Mode is 5 or 10 or 17?" with sample key presses":"")}.",Muted);
            RenderLightingFrame();UpdatePreviewTimer();
        }
        else
        {
            foreach(var (v,b) in layers)Highlight(b,v==layer);
            var k=A75VisualLayout.Keys.First(x=>x.RemapSlot==slot);bool editable=A75RgbTrial.CanEditRemap(layer,slot);assignmentChoices.IsEnabled=editable;foreach(var (usage,b) in fnTargets)
            {
                b.IsEnabled=A75FnPermissions.CanAssign(layer,slot,usage,fnPermission);
                string? risk=A75FnPermissions.RiskReason(slot,usage);
                b.ToolTip=layer!=1?"Additional physical Fn/Fn2 assignments require the Default layer.":risk??"Experimental additional layer key. Enable the first option to edit.";
            }
            SetText(detail,$"{LayerName(layer)} · {k.Label} · {EntryName(remap.Entry(layer,slot))}"+(editable?"":" — protected captured key")+(draft.HasAdditionalFnAssignments?" · Additional Fn/Fn2 assignment present: apply requires the appropriate permission.":""),Ink);
        }
    }
}
