using Driver;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using WpfApp.Extensions;
using WpfApp.Profile;
using Path = System.IO.Path;

namespace WpfApp.Components;

public sealed record ProcessRow
{
    public string ProcessPath { get; set; }
    public string ProcessName { get => Path.GetFileName(ProcessPath); }
    public Process? Process { get; set; }

    public ProcessRow(string processPath)
    {
        ProcessPath = processPath;
    }

    public ProcessRow(Process process)
    {
        Process = process;
        ProcessPath = process.GetPathFromProcessId();
    }
}

public partial class ProcessSelector : Window
{
    private ObservableCollection<ProcessRow> ActiveProcesses { get; set; } = [];
    public ObservableCollection<ProcessRow> StoredProcesses { get; } = [];
    private readonly ProfileItem profileItem;
    private readonly Func<string, ProfileItem?> otherOwner;

    public ProcessSelector(ProfileItem profileItem, Func<string, ProfileItem?> otherOwner)
    {
        InitializeComponent();
        this.profileItem = profileItem;
        this.otherOwner = otherOwner;
        DialogTitle.Text = $"Triggers — {profileItem.Name}";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        AcrylicHelper.EnableAcrylic(this, 0xC0281A1A);
        RefreshActiveProcesses();
    }

    private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1) DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    public void SetStoredProcesses(string[] processes)
    {
        StoredProcesses.Clear();
        storedProcesses.ItemsSource = StoredProcesses;
        foreach (var process in A75ProcessTriggers.Unique(processes))
        {
            StoredProcesses.Add(new ProcessRow(process));
        }
        var conflict = StoredProcesses.FirstOrDefault(p => otherOwner(p.ProcessPath) is not null);
        if (conflict is not null)
            StatusText.Text = $"{conflict.ProcessName} is also assigned to another profile. Remove the conflicting assignment before automatic switching.";
    }

    private void AddProcessManually_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            DefaultExt = ".exe",
            Filter = "Executables (.exe)|*.exe",
            Multiselect = true,
        };

        if (dialog.ShowDialog(this) == true)
        {
            foreach (var path in dialog.FileNames)
            {
                TryAssign(path);
            }
        }
    }

    private void RefreshActiveProcesses()
    {
        ActiveProcesses.Clear();
        activeProcesses.ItemsSource = ActiveProcesses;
        // Multiple running windows/processes may refer to the same executable.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in ProcessExtensions.ActiveProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.IsThisProcess() || !process.IsWindowedProcess()) continue;
                    var path = process.GetPathFromProcessId();
                    var key = A75ProcessTriggers.Key(path);
                    if (key.Length > 0 && seen.Add(key)) ActiveProcesses.Add(new ProcessRow(path));
                }
                catch (InvalidOperationException) { /* process exited during enumeration */ }
                catch (System.ComponentModel.Win32Exception) { /* inaccessible process */ }
            }
        }
    }

    private void RefreshActiveProcesses_Click(object sender, RoutedEventArgs e)
    {
        RefreshActiveProcesses();
    }

    private void ActiveToStoredClick(object sender, RoutedEventArgs e)
    {
        if (activeProcesses.SelectedItem is ProcessRow item) TryAssign(item.ProcessPath);
    }

    private void TryAssign(string path)
    {
        if (A75ProcessTriggers.Key(path).Length == 0) return;
        var existing = StoredProcesses.FirstOrDefault(p => A75ProcessTriggers.Same(p.ProcessPath, path));
        if (existing is not null)
        {
            StatusText.Text = $"{existing.ProcessName} is already assigned to {profileItem.Name}.";
            SelectStored(existing);
            return;
        }
        if (otherOwner(path) is { } owner)
        {
            StatusText.Text = $"{Path.GetFileName(path)} is assigned to {owner.Name}. Remove it there first.";
            return;
        }
        var row = new ProcessRow(path);
        StoredProcesses.Add(row);
        StatusText.Text = $"Added {row.ProcessName} to {profileItem.Name}.";
        SelectStored(row);
    }

    private void SelectStored(ProcessRow row)
    {
        activeProcesses.SelectedItem = null;
        storedProcesses.SelectedItem = row;
        storedProcesses.ScrollIntoView(row);
        storedProcesses.Focus();
        if (storedProcesses.ItemContainerGenerator.ContainerFromItem(row) is System.Windows.Controls.ListBoxItem container)
            container.Focus();
    }

    private void RemoveStoredClick(object sender, RoutedEventArgs e) => RemoveSelected();

    private void RemoveSelected()
    {
        if (storedProcesses.SelectedItem is not ProcessRow item) return;
        int index = storedProcesses.SelectedIndex;
        StoredProcesses.Remove(item);
        StatusText.Text = $"Removed {item.ProcessName} from {profileItem.Name}.";
        var running = ActiveProcesses.FirstOrDefault(p => A75ProcessTriggers.Same(p.ProcessPath, item.ProcessPath));
        if (running is not null)
        {
            storedProcesses.SelectedItem = null;
            activeProcesses.SelectedItem = running;
            activeProcesses.ScrollIntoView(running);
            activeProcesses.Focus();
            if (activeProcesses.ItemContainerGenerator.ContainerFromItem(running) is System.Windows.Controls.ListBoxItem container)
                container.Focus();
        }
        else if (StoredProcesses.Count > 0) SelectStored(StoredProcesses[Math.Min(index, StoredProcesses.Count - 1)]);
        else activeProcesses.Focus();
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Left && activeProcesses.SelectedItem is ProcessRow row)
        {
            e.Handled = true;
            if (!e.IsRepeat) TryAssign(row.ProcessPath);
        }
        else if (e.Key == Key.Right && storedProcesses.SelectedItem is ProcessRow)
        {
            e.Handled = true;
            if (!e.IsRepeat) RemoveSelected();
        }
        else if (e.Key == Key.Enter && activeProcesses.IsKeyboardFocusWithin && activeProcesses.SelectedItem is ProcessRow active)
        {
            e.Handled = true;
            if (!e.IsRepeat) TryAssign(active.ProcessPath);
        }
        else if (e.Key == Key.Delete && storedProcesses.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            if (!e.IsRepeat) RemoveSelected();
        }
    }
}
