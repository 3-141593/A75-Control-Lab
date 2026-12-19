using Driver;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using DataGrid=System.Windows.Controls.DataGrid;
using Button=System.Windows.Controls.Button;
using TextBox=System.Windows.Controls.TextBox;
using ComboBox=System.Windows.Controls.ComboBox;
using CheckBox=System.Windows.Controls.CheckBox;
using Orientation=System.Windows.Controls.Orientation;
using HorizontalAlignment=System.Windows.HorizontalAlignment;
using MessageBox=System.Windows.MessageBox;
using Color=System.Windows.Media.Color;
using Binding=System.Windows.Data.Binding;
namespace WpfApp.Macros;

internal sealed class A75MacroPanel : System.Windows.Controls.UserControl
{
    private readonly A75MacroRuntime runtime;
    private readonly Action close;
    private A75Macro editing=new();
    private ObservableCollection<A75MacroStep> steps=new();
    private readonly StackPanel body=new();
    private readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
    private TextBox? name;
    private ComboBox? mode;
    private DataGrid? grid;
    private int page;
    private bool switchingPage;
    private bool cleaned;
    private CheckBox? initialDelay;
    private TextBlock? recordingStatus;
    private readonly List<Button> navigation=new();
    private ComboBox? macroSelector;
    private static SolidColorBrush Ink=>new(Color.FromRgb(238,238,244));
    private static SolidColorBrush Muted=>new(Color.FromRgb(163,175,190));
    private static TextBlock Text(string s,int size=13)=>new(){Text=s,FontSize=size,Foreground=Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
    private Button Btn(string title,Action action,bool primary=false)
    {
        var b=new Button{Content=title,Margin=new Thickness(0,0,8,8),Padding=new Thickness(12,6,12,6),MinHeight=32};
        if(TryFindResource(primary?"A75EditorPrimaryButton":"A75EditorButton") is Style style)b.Style=style;
        b.Click+=(_,_)=>{try{action();}catch(Exception ex){Tell(ex.Message);}};return b;
    }
    internal A75MacroPanel(A75MacroRuntime runtime,Action close,string? id=null,bool editor=false)
    {
        this.runtime=runtime;this.close=close;
        if(id is null&&editor)id=A75MacroStore.All.OrderBy(m=>m.Name).FirstOrDefault()?.Id;
        if(id is not null && A75MacroStore.Find(id) is {} existing)editing=existing.Copy();
        steps=new(editing.Steps.Select(s=>s.Copy()));
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/A75EditorStyles.xaml")});
        Foreground=Ink;
        var root=new Grid();root.ColumnDefinitions.Add(new(){Width=new GridLength(160)});root.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var title=Text("Macros",21);Grid.SetColumnSpan(title,2);root.Children.Add(title);
        var nav=new StackPanel{Background=new SolidColorBrush(Color.FromRgb(16,25,35)),Margin=new Thickness(0,0,16,0)};
        string[] labels=["Record","Editor","Manage"];
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;var button=Btn(labels[i],()=>SelectPage(index));
            button.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Left;
            navigation.Add(button);nav.Children.Add(button);
        }
        nav.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Up or Key.Down))return;
            int target=Math.Clamp(page+(e.Key==Key.Up?-1:1),0,2);
            SelectPage(target);navigation[page].Focus();e.Handled=true;
        };
        Grid.SetRow(nav,1);root.Children.Add(nav);
        var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        var footer=new StackPanel();footer.Children.Add(message);var buttons=new WrapPanel();buttons.Children.Add(Btn("Save macro",Save,true));buttons.Children.Add(Btn("Close",Close));footer.Children.Add(buttons);Grid.SetRow(footer,2);Grid.SetColumnSpan(footer,2);root.Children.Add(footer);Content=root;
        runtime.RecordingStopped+=OnRecorded;
        Unloaded+=(_,_)=>Cleanup();IsVisibleChanged+=(_,_)=>{if(!IsVisible)Cleanup();};
        SelectPage(editor||id is not null?1:0);
        if(A75MacroStore.LoadError is string error)Tell(error);
    }
    private void Tell(string value){message.Foreground=Muted;message.Text=value;}
    private void PullFields()
    {
        if(name is not null)editing.Name=name.Text.Trim();
        if(mode?.SelectedIndex is >=0)editing.Playback=(A75MacroPlayback)mode.SelectedIndex;
        if(initialDelay is not null)editing.IncludeInitialDelay=initialDelay.IsChecked==true;
        if(grid is not null && (!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true)||HasErrors(grid)))
            throw new ArgumentException("Correct the highlighted key or delay before continuing.");
    }
    private static bool HasErrors(DependencyObject o)
    {
        if(Validation.GetHasError(o))return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)if(HasErrors(VisualTreeHelper.GetChild(o,i)))return true;
        return false;
    }
    private void SelectPage(int selected)
    {
        if(switchingPage||cleaned)return;
        switchingPage=true;
        try
        {
            try{PullFields();}catch(Exception ex){Tell(ex.Message);return;}
            if(runtime.Recording)runtime.EndRecording();
            page=selected;
            foreach(var button in navigation)
            {
                bool active=navigation.IndexOf(button)==page;
                button.Background=new SolidColorBrush(active?Color.FromRgb(108,65,154):Color.FromRgb(22,33,43));
                button.Foreground=Ink;
                button.BorderBrush=new SolidColorBrush(active?Color.FromRgb(155,114,207):Color.FromRgb(51,64,78));
            }
            body.Children.Clear();name=null;mode=null;grid=null;initialDelay=null;recordingStatus=null;macroSelector=null;
            if(page==2){Manage();return;}
        if(page==0)
        {
            body.Children.Add(Btn("New macro",()=>{if(!ConfirmDiscard())return;editing=new();steps=new();name=null;mode=null;grid=null;initialDelay=null;SelectPage(page);}));
            body.Children.Add(Text("Name"));name=new TextBox{Text=editing.Name,MaxLength=80,Margin=new Thickness(0,0,0,10)};body.Children.Add(name);
        }
        else BuildMacroSelector();
        body.Children.Add(Text("Playback"));mode=new ComboBox{ItemsSource=new[]{"Once","Repeat while held","Toggle — press again to stop"},SelectedIndex=(int)editing.Playback,Margin=new Thickness(0,0,0,12)};body.Children.Add(mode);
        initialDelay=new CheckBox{Content="Include delay before the first event",IsChecked=editing.IncludeInitialDelay,Foreground=Ink,Margin=new Thickness(0,0,0,12)};
        body.Children.Add(initialDelay);
        body.Children.Add(Text("Software playback requires this app to remain open. F12 stops recording or playback. Windows may block input into elevated applications.",12));
        if(page==0)
        {
            body.Children.Add(Text("Recording captures keyboard input from any keyboard until you stop. Switch to the target window with your mouse. Delays are recorded in milliseconds. F12 is excluded.",13));
            var controls=new WrapPanel();controls.Children.Add(Btn("Start recording",()=>
            {
                PullFields();
                if(steps.Count>0 && MessageBox.Show("Replace this macro's events with a new recording?","Record macro",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                runtime.StartRecording();Tell("Recording… press F12 or click Stop recording. Do not type passwords while recording.");
            }));
            controls.Children.Add(Btn("Stop recording",()=>{if(runtime.Recording)runtime.EndRecording();}));body.Children.Add(controls);
            recordingStatus=Text($"{steps.Count} recorded events. Open Editor to inspect or change them.");body.Children.Add(recordingStatus);
        }
        else
        {
            body.Children.Add(Text("Delay is the wait BEFORE this event, in milliseconds. The first delay is skipped unless enabled above. Key accepts a Windows key name (A, LeftCtrl, Up…), or a virtual-key number such as 0x41. Every Down needs an Up.",12));
            grid=new DataGrid{ItemsSource=steps,AutoGenerateColumns=false,CanUserAddRows=false,CanUserSortColumns=false,CanUserDeleteRows=false,MinHeight=160,MaxHeight=330,Background=new SolidColorBrush(Color.FromRgb(16,25,35)),Foreground=Ink,RowBackground=new SolidColorBrush(Color.FromRgb(22,33,43)),AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(26,38,51)),GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,SelectionMode=DataGridSelectionMode.Single,HeadersVisibility=DataGridHeadersVisibility.Column};
            grid.Columns.Add(new DataGridTextColumn{Header="Key",Binding=new Binding("Key"){Converter=new MacroKeyConverter(),ValidatesOnExceptions=true},Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
            grid.Columns.Add(new DataGridComboBoxColumn{Header="Action",ItemsSource=new[]{new Direction("Down",true),new Direction("Up",false)},DisplayMemberPath="Name",SelectedValuePath="Down",SelectedValueBinding=new Binding("Down"),Width=85});
            grid.Columns.Add(new DataGridTextColumn{Header="Delay (ms)",Binding=new Binding("DelayMs"){ValidatesOnExceptions=true},Width=100});
            grid.Columns.Add(new DataGridCheckBoxColumn{Header="Extended",Binding=new Binding("Extended"),Width=80});
            body.Children.Add(grid);
            var controls=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            controls.Children.Add(Btn("Add key press",()=>{PullFields();steps.Add(new(){Key=65,Down=true});steps.Add(new(){Key=65,Down=false,DelayMs=50});}));
            controls.Children.Add(Btn("Add event",()=>{PullFields();steps.Add(new());}));
            controls.Children.Add(Btn("Remove event",()=>{PullFields();if(grid.SelectedItem is A75MacroStep s)steps.Remove(s);}));
            controls.Children.Add(Btn("Move up",()=>Move(-1)));controls.Children.Add(Btn("Move down",()=>Move(1)));body.Children.Add(controls);
        }
        }
        finally{switchingPage=false;}
    }
    private sealed record MacroChoice(string Id,string Name);
    private void BuildMacroSelector()
    {
        var choices=A75MacroStore.All.OrderBy(m=>m.Name).Select(m=>new MacroChoice(m.Id,m.Name)).ToList();
        if(choices.All(m=>m.Id!=editing.Id))choices.Insert(0,new(editing.Id,editing.Name+" (unsaved)"));
        var selector=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=editing.Id,Margin=new Thickness(0,0,0,12),MinHeight=32};
        macroSelector=selector;
        selector.SelectionChanged+=(_,e)=>
        {
            if(switchingPage||!ReferenceEquals(e.OriginalSource,selector)||selector.SelectedItem is not MacroChoice choice||choice.Id==editing.Id)return;
            selector.IsDropDownOpen=false;
            // Finish ComboBox mouse/focus processing before replacing its page.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
            {
                if(cleaned||page!=1||!ReferenceEquals(macroSelector,selector)||selector.SelectedItem is not MacroChoice current||current.Id!=choice.Id)return;
                try
                {
                    if(!ConfirmDiscard()){ResetSelector();return;}
                    if(A75MacroStore.Find(choice.Id) is not {} selected){ResetSelector();return;}
                    editing=selected.Copy();steps=new(editing.Steps.Select(s=>s.Copy()));
                    name=null;mode=null;grid=null;initialDelay=null;SelectPage(1);
                }
                catch(Exception ex){Tell(ex.Message);ResetSelector();}
            }));
        };
        void ResetSelector()
        {
            switchingPage=true;
            try{selector.SelectedValue=editing.Id;}finally{switchingPage=false;}
        }
        body.Children.Add(selector);
    }
    private sealed record Direction(string Name,bool Down);
    private void Move(int delta){PullFields();int index=grid?.SelectedIndex??-1;int target=index+delta;if(index>=0&&target>=0&&target<steps.Count){steps.Move(index,target);grid!.SelectedIndex=target;}}
    private void OnRecorded()
    {
        steps=new(runtime.EndRecording());
        void UpdateStatus()
        {
            if(cleaned)return;
            if(recordingStatus is not null)recordingStatus.Text=$"{steps.Count} recorded events. Open Editor to inspect or change them.";
            Tell($"Recorded {steps.Count} events. Review in Editor, then Save macro.");
        }
        if(Dispatcher.CheckAccess())UpdateStatus();else Dispatcher.BeginInvoke(UpdateStatus);
    }
    private bool ConfirmDiscard()
    {
        PullFields();
        var old=A75MacroStore.Find(editing.Id);
        bool changed=old is null ? steps.Count>0||editing.Name!="New macro"||editing.Playback!=A75MacroPlayback.Once||editing.IncludeInitialDelay
            : old.Name!=editing.Name||old.Playback!=editing.Playback||old.IncludeInitialDelay!=editing.IncludeInitialDelay||!old.Steps.SequenceEqual(steps);
        return !changed || MessageBox.Show("Discard the unsaved macro edits?","Macros",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
    }
    private void Save()
    {
        if(page==2){Tell("Select Record or Editor to create or save a macro.");return;}
        if(runtime.Recording)runtime.EndRecording();
        PullFields();editing.Steps=steps.Select(s=>s.Copy()).ToList();A75MacroStore.Save(editing);if(page==1)SelectPage(1);Tell("Macro saved. Select a physical key in Remap → Macro to assign it, then Save & apply.");
    }
    private void Manage()
    {
        body.Children.Add(Text("Manage macros",18));body.Children.Add(Text("Hidden macros stay assigned and can be shown again here. Deleting a macro restores its previous key assignments. Saved profiles and open drafts are updated. Apply a profile if its mappings were not activated in this session.",12));
        foreach(var macro in A75MacroStore.All.ToArray())
        {
            var row=new StackPanel{Margin=new Thickness(0,0,0,10)};row.Children.Add(Text(macro.Name+(macro.Hidden?" (hidden)":"")));
            var buttons=new WrapPanel();buttons.Children.Add(Btn("Edit",()=>{if(!ConfirmDiscard())return;editing=macro.Copy();steps=new(editing.Steps.Select(s=>s.Copy()));name=null;mode=null;grid=null;initialDelay=null;SelectPage(1);}));
            buttons.Children.Add(Btn(macro.Hidden?"Show":"Hide",()=>{A75MacroStore.Hide(macro.Id,!macro.Hidden);if(editing.Id==macro.Id)editing.Hidden=!macro.Hidden;SelectPage(2);}));
            buttons.Children.Add(Btn("Delete",()=>{if(ConfirmDelete(macro)){A75MacroStore.Delete(macro.Id);runtime.Stop();if(editing.Id==macro.Id){editing=new();steps=new();}SelectPage(2);}}));row.Children.Add(buttons);body.Children.Add(row);
        }
    }
    internal static bool ConfirmDelete(A75Macro macro)=>MessageBox.Show($"Delete '{macro.Name}'? This will restore its previous key assignments in saved profiles and open drafts. The active keyboard remap is restored when available; a failed write cancels deletion.","Delete macro",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    private void Cleanup(){cleaned=true;if(runtime.Recording)runtime.EndRecording();runtime.RecordingStopped-=OnRecorded;runtime.Stop();}
    internal void RequestClose()=>Close();
    private void Close(){if(runtime.Recording)runtime.EndRecording();if(!ConfirmDiscard())return;Cleanup();close();}
}
internal sealed class MacroKeyConverter : IValueConverter
{
    public object Convert(object value,Type type,object parameter,CultureInfo culture)=>KeyInterop.KeyFromVirtualKey((int)value).ToString();
    public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)
    {
        string text=value?.ToString()?.Trim()??"";
        if(text.Length==1&&char.IsDigit(text[0]))return 0x30+text[0]-'0';
        if(text.StartsWith("0x",StringComparison.OrdinalIgnoreCase))return int.Parse(text[2..],NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        if(text.Length>1&&int.TryParse(text,out int vk))return vk;
        if(!Enum.TryParse<Key>(text,true,out var key)||key==Key.None)throw new FormatException("Enter a Windows key name or virtual-key number.");
        return KeyInterop.VirtualKeyFromKey(key);
    }
}
