using Driver;
using WpfApp.Macros;
using System.Windows;
using System.Windows.Controls;
using ContextMenu=System.Windows.Controls.ContextMenu;
using MenuItem=System.Windows.Controls.MenuItem;
using Button=System.Windows.Controls.Button;
using CheckBox=System.Windows.Controls.CheckBox;
namespace WpfApp;

internal sealed partial class A75ProtocolPreview
{
    private WrapPanel? macroList;
    private bool showHiddenMacros;
    private int remapCategory;
    private UIElement BuildMacroPage()
    {
        var panel=new StackPanel();
        panel.Children.Add(Text("Macros",17,Ink,true));
        panel.Children.Add(Text("Click a macro to assign it to the selected key and layer. Save & apply activates the assignment. Software macros need this app running. Save & apply again after restarting the app. F13–F24 triggers are reserved across Windows keyboards (maximum 12 assignments per profile).",12,Muted));
        macroList=new WrapPanel{Margin=new Thickness(0,10,0,6)};panel.Children.Add(macroList);
        var actions=new WrapPanel{Margin=new Thickness(0,4,0,0)};
        actions.Children.Add(Btn("＋ Add macro",()=>OpenMacros()));
        actions.Children.Add(Btn("Edit macros",()=>OpenMacros(editor:true),true));
        var hidden=new CheckBox{Content="Show hidden macros",IsChecked=showHiddenMacros,Foreground=Ink,VerticalAlignment=System.Windows.VerticalAlignment.Center,Margin=new Thickness(5,0,0,6)};
        hidden.Click+=(_,_)=>{showHiddenMacros=hidden.IsChecked==true;RefreshMacroList();};actions.Children.Add(hidden);
        panel.Children.Add(actions);RefreshMacroList();return panel;
    }
    private void OpenMacros(string? id=null,bool editor=false)
    {
        if(Window.GetWindow(this) is MainWindow window)window.ShowMacroManager(id,editor);
        else throw new InvalidOperationException("Open the main driver window to manage macros.");
    }
    private void RefreshMacroList()
    {
        if(macroList is null)return;
        macroList.Children.Clear();
        if(A75MacroStore.LoadError is string error)macroList.Children.Add(Text(error,12,Muted));
        var macros=A75MacroStore.All.Where(m=>showHiddenMacros||!m.Hidden).OrderBy(m=>m.Name).ToArray();
        if(macros.Length==0)macroList.Children.Add(Text("No visible macros. Click Add macro to record or create one.",13,Muted));
        foreach(var macro in macros)
        {
            var button=Btn(macro.Name+(macro.Hidden?" (hidden)":""),()=>
            {
                A75MacroAssignments.Assign(draft,layer,slot,macro.Id);Dirty();Refresh();
            });
            button.ToolTip=$"{macro.Steps.Count} events · {macro.Playback} · Right-click to edit, hide or delete";
            var menu=new ContextMenu();
            void Item(string label,Action run){var item=new MenuItem{Header=label};item.Click+=(_,_)=>{try{run();}catch(Exception ex){System.Windows.MessageBox.Show(ex.Message,"Macros");}};menu.Items.Add(item);}
            Item("Edit",()=>OpenMacros(macro.Id));
            Item(macro.Hidden?"Show":"Hide",()=>A75MacroStore.Hide(macro.Id,!macro.Hidden));
            Item("Delete",()=>{if(A75MacroPanel.ConfirmDelete(macro)){A75MacroRuntime.Current?.Stop();A75MacroStore.Delete(macro.Id);}});
            button.ContextMenu=menu;
            button.HorizontalAlignment=System.Windows.HorizontalAlignment.Left;
            button.Padding=new Thickness(12,6,12,6);button.MinHeight=34;
            macroList.Children.Add(button);
        }
    }
    internal void RestoreDeletedMacro(string id)
    {
        foreach(int key in draft.MacroBindings.Where(kv=>kv.Value.MacroId==id).Select(kv=>kv.Key).ToArray())A75MacroAssignments.Remove(draft,key);
        foreach(int key in savedDraft.MacroBindings.Where(kv=>kv.Value.MacroId==id).Select(kv=>kv.Key).ToArray())A75MacroAssignments.Remove(savedDraft,key);
        if(!lighting){Dirty();Refresh();}
    }
    private void OnMacroLibraryChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(OnMacroLibraryChanged);return;}
        RefreshMacroList();Refresh();
    }
}
