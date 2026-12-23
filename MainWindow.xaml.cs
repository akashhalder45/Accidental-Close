using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Accidental_Close;

public sealed class AppListItem
{
    public string Name { get; init; } = string.Empty;
    public ImageSource? Icon { get; init; }
    public override string ToString() => Name;
}

public partial class MainWindow : Window
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupAppName = "AccidentalCloseGuard";

    private readonly AppSettings _settings;
    private readonly MouseHookService _mouseHook;
    private readonly TrayIconManager _trayIcon;
    private readonly Action _exitAction;
    private bool _isInitializing = true;
    private bool _hasShownMinimizeTip;

    public MainWindow(
        AppSettings settings,
        MouseHookService mouseHook,
        TrayIconManager trayIcon,
        Action exitAction)
    {
        InitializeComponent();

        _settings = settings;
        _mouseHook = mouseHook;
        _trayIcon = trayIcon;
        _exitAction = exitAction;

        Icon = _trayIcon.GetAppIconSource();

        RestoreWindowGeometry();
        LoadUiFromSettings();
        ShowSection(HomePanel, "Home");
        _isInitializing = false;

        LocationChanged += (_, _) => SaveWindowGeometry();
        SizeChanged += (_, _) => SaveWindowGeometry();
    }

    private void RestoreWindowGeometry()
    {
        if (_settings.WindowWidth >= MinWidth)
            Width = _settings.WindowWidth;
        if (_settings.WindowHeight >= MinHeight)
            Height = _settings.WindowHeight;

        if (_settings.WindowLeft.HasValue && _settings.WindowTop.HasValue)
        {
            double left = _settings.WindowLeft.Value;
            double top = _settings.WindowTop.Value;

            if (left >= SystemParameters.VirtualScreenLeft - 50 &&
                left <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
                top >= SystemParameters.VirtualScreenTop - 20 &&
                top <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
        }
    }

    private void SaveWindowGeometry()
    {
        if (_isInitializing || WindowState != WindowState.Normal)
            return;

        _settings.WindowWidth = Width;
        _settings.WindowHeight = Height;
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _settings.Save();
    }

    private void LoadUiFromSettings()
    {
        SyncProtectionState();
        CustomTitlebarCheckBox.IsChecked = _settings.EnableCustomTitlebarFallback;
        InterceptAltF4CheckBox.IsChecked = _settings.InterceptAltF4;
        ShowPopupNearCursorCheckBox.IsChecked = _settings.ShowPopupNearCursor;
        if (_settings.ProtectAllApps)
            ProtectAllAppsRadio.IsChecked = true;
        else
            ProtectSelectedAppsRadio.IsChecked = true;

        ProtectedAppsEditorPanel.Visibility = _settings.ProtectAllApps ? Visibility.Collapsed : Visibility.Visible;
        RefreshSystemAppsList();

        ProtectedAppsListBox.Items.Clear();
        foreach (string proc in _settings.ProtectedProcesses)
        {
            ProtectedAppsListBox.Items.Add(CreateAppListItem(proc, FindExePathForProcess(proc)));
        }

        ExcludedListBox.Items.Clear();
        foreach (string proc in _settings.ExcludedProcesses)
        {
            ExcludedListBox.Items.Add(CreateAppListItem(proc, FindExePathForProcess(proc)));
        }
        UpdateExcludedCardState();
    }

    private void RestoreActiveSection()
    {
        switch (_settings.ActiveSection)
        {
            case "Settings":
                ShowSection(SettingsPanel, "Settings");
                break;
            case "About":
                ShowSection(AboutPanel, "About");
                break;
            default:
                ShowSection(HomePanel, "Home");
                break;
        }
    }

    public void SyncProtectionState()
    {
        bool active = _settings.IsProtectionEnabled;
        StatusTitleText.Text = active ? "Protection is Active" : "Protection is Paused";
        StatusDot.Fill = new SolidColorBrush(active
            ? System.Windows.Media.Color.FromRgb(34, 197, 94)
            : System.Windows.Media.Color.FromRgb(156, 163, 175));
        ToggleProtectionButton.Content = active ? "Pause" : "Resume";
        ToggleProtectionButton.Background = new SolidColorBrush(active
            ? System.Windows.Media.Color.FromRgb(37, 99, 235)
            : System.Windows.Media.Color.FromRgb(22, 163, 74));
    }

    private void ShowSection(UIElement target, string sectionName)
    {
        HomePanel.Visibility = target == HomePanel ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = target == SettingsPanel ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = target == AboutPanel ? Visibility.Visible : Visibility.Collapsed;

        if (!_isInitializing)
        {
            _settings.ActiveSection = sectionName;
            _settings.Save();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        SaveWindowGeometry();
        _settings.Save();
        Hide();

        if (!_hasShownMinimizeTip)
        {
            _hasShownMinimizeTip = true;
            _trayIcon.ShowBalloon(
                "Accidental Close Guard",
                "Still running in the system tray beside your clock/Wi-Fi icon.");
        }
    }

    private void HomeMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowSection(HomePanel, "Home");
    }

    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowSection(SettingsPanel, "Settings");
    }

    private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowSection(AboutPanel, "About");
    }

    private void ToggleProtectionButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.IsProtectionEnabled = !_settings.IsProtectionEnabled;
        _settings.Save();
        _mouseHook.IsEnabled = _settings.IsProtectionEnabled;
        _trayIcon.SetProtectionState(_settings.IsProtectionEnabled);
        SyncProtectionState();
    }

    private void CustomTitlebarCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.EnableCustomTitlebarFallback = CustomTitlebarCheckBox.IsChecked == true;
        _settings.Save();
        _mouseHook.EnableCustomTitlebarFallback = _settings.EnableCustomTitlebarFallback;
    }

    private void InterceptAltF4CheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.InterceptAltF4 = InterceptAltF4CheckBox.IsChecked == true;
        _settings.Save();
        _mouseHook.InterceptAltF4 = _settings.InterceptAltF4;
    }

    private void ShowPopupNearCursorCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.ShowPopupNearCursor = ShowPopupNearCursorCheckBox.IsChecked == true;
        _settings.Save();
    }

    private readonly Dictionary<string, string> _knownAppPaths = new(StringComparer.OrdinalIgnoreCase);

    private void RefreshSystemAppsList()
    {
        var apps = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (Process proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(proc.ProcessName))
                    {
                        string? exePath = null;
                        try { exePath = proc.MainModule?.FileName; } catch { }
                        if (!apps.ContainsKey(proc.ProcessName) || (!string.IsNullOrEmpty(exePath) && string.IsNullOrEmpty(apps[proc.ProcessName])))
                            apps[proc.ProcessName] = exePath;
                    }
                }
                catch { }
                finally { proc.Dispose(); }
            }
        }
        catch { }

        try
        {
            using RegistryKey? appPaths = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths", false);
            if (appPaths != null)
            {
                foreach (string subKeyName in appPaths.GetSubKeyNames())
                {
                    string name = Path.GetFileNameWithoutExtension(subKeyName);
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    using RegistryKey? subKey = appPaths.OpenSubKey(subKeyName, false);
                    string? exePath = (subKey?.GetValue(null) as string)?.Trim('"');
                    if (!apps.ContainsKey(name) || (!string.IsNullOrEmpty(exePath) && string.IsNullOrEmpty(apps[name])))
                        apps[name] = exePath;
                }
            }
        }
        catch { }

        _knownAppPaths.Clear();
        foreach (var kvp in apps)
        {
            if (!string.IsNullOrWhiteSpace(kvp.Value))
                _knownAppPaths[kvp.Key] = kvp.Value!;
        }

        string currentText = SystemAppsComboBox.Text;
        string currentExcludeText = ExcludeAppsComboBox.Text;
        var itemList = apps
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kvp => CreateAppListItem(kvp.Key, kvp.Value))
            .ToList();
        SystemAppsComboBox.ItemsSource = itemList;
        SystemAppsComboBox.Text = currentText;
        ExcludeAppsComboBox.ItemsSource = itemList;
        ExcludeAppsComboBox.Text = currentExcludeText;
    }

    private string? FindExePathForProcess(string processName)
    {
        if (_knownAppPaths.TryGetValue(processName, out string? knownPath))
            return knownPath;

        try
        {
            foreach (Process proc in Process.GetProcessesByName(processName))
            {
                try
                {
                    string? path = proc.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(path)) return path;
                }
                catch { }
                finally { proc.Dispose(); }
            }
        }
        catch { }

        return null;
    }

    private static AppListItem CreateAppListItem(string name, string? exePath)
    {
        ImageSource? iconSource = null;
        if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
        {
            try
            {
                using System.Drawing.Icon? icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (icon != null)
                {
                    BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();
                    iconSource = bmp;
                }
            }
            catch { }
        }

        return new AppListItem { Name = name, Icon = iconSource };
    }

    private void RefreshSystemAppsButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshSystemAppsList();
    }

    private void AddSystemAppButton_Click(object sender, RoutedEventArgs e)
    {
        string raw = SystemAppsComboBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        if (raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            raw = raw[..^4];

        if (!_mouseHook.ProtectedProcesses.Contains(raw))
        {
            _mouseHook.ProtectedProcesses.Add(raw);
            _settings.ProtectedProcesses.Add(raw);
            ProtectedAppsListBox.Items.Add(CreateAppListItem(raw, FindExePathForProcess(raw)));
            _settings.Save();
        }

        SystemAppsComboBox.Text = string.Empty;
    }

    private void HomeProtectionScope_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        bool protectAll = ProtectAllAppsRadio.IsChecked == true;
        _settings.ProtectAllApps = protectAll;
        _settings.Save();
        _mouseHook.ProtectAllApps = protectAll;
        ProtectedAppsEditorPanel.Visibility = protectAll ? Visibility.Collapsed : Visibility.Visible;
        UpdateExcludedCardState();
    }

    private void UpdateExcludedCardState()
    {
        ExcludedAppsCard.IsEnabled = _settings.ProtectAllApps;
        ExcludedAppsCard.Opacity = _settings.ProtectAllApps ? 1.0 : 0.5;
    }

    private void AddExcludeAppButton_Click(object sender, RoutedEventArgs e)
    {
        string raw = ExcludeAppsComboBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        if (raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            raw = raw[..^4];

        if (!_mouseHook.ExcludedProcesses.Contains(raw))
        {
            _mouseHook.ExcludedProcesses.Add(raw);
            _settings.ExcludedProcesses.Add(raw);
            ExcludedListBox.Items.Add(CreateAppListItem(raw, FindExePathForProcess(raw)));
            _settings.Save();
        }

        ExcludeAppsComboBox.Text = string.Empty;
    }

    private void BrowseProtectedAppButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select Application (.exe) to Protect",
            Filter = "Executable Files (*.exe)|*.exe",
            CheckFileExists = true,
            Multiselect = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        bool changed = false;
        foreach (string filePath in dialog.FileNames)
        {
            string processName = Path.GetFileNameWithoutExtension(filePath);
            if (string.IsNullOrWhiteSpace(processName))
                continue;

            if (!_mouseHook.ProtectedProcesses.Contains(processName))
            {
                _mouseHook.ProtectedProcesses.Add(processName);
                _settings.ProtectedProcesses.Add(processName);
                ProtectedAppsListBox.Items.Add(CreateAppListItem(processName, filePath));
                changed = true;
            }
        }

        if (changed)
        {
            _settings.Save();
        }
    }

    private void RemoveProtectedAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (ProtectedAppsListBox.SelectedItem is not AppListItem selected) return;

        _mouseHook.ProtectedProcesses.Remove(selected.Name);
        _settings.ProtectedProcesses.RemoveAll(p => string.Equals(p, selected.Name, StringComparison.OrdinalIgnoreCase));
        _settings.Save();
        ProtectedAppsListBox.Items.Remove(selected);
    }

    private void BrowseExcludeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select Application (.exe) to Exclude",
            Filter = "Executable Files (*.exe)|*.exe",
            CheckFileExists = true,
            Multiselect = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        bool changed = false;
        foreach (string filePath in dialog.FileNames)
        {
            string processName = Path.GetFileNameWithoutExtension(filePath);
            if (string.IsNullOrWhiteSpace(processName))
                continue;

            if (!_mouseHook.ExcludedProcesses.Contains(processName))
            {
                _mouseHook.ExcludedProcesses.Add(processName);
                _settings.ExcludedProcesses.Add(processName);
                ExcludedListBox.Items.Add(CreateAppListItem(processName, filePath));
                changed = true;
            }
        }

        if (changed)
        {
            _settings.Save();
        }
    }

    private void RemoveExcludeButton_Click(object sender, RoutedEventArgs e)
    {
        if (ExcludedListBox.SelectedItem is not AppListItem selected) return;

        _mouseHook.ExcludedProcesses.Remove(selected.Name);
        _settings.ExcludedProcesses.RemoveAll(p => string.Equals(p, selected.Name, StringComparison.OrdinalIgnoreCase));
        _settings.Save();
        ExcludedListBox.Items.Remove(selected);
    }

    private void HideToTrayButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.Save();
        _exitAction();
    }

    private static bool IsStartupEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, false);
            return key?.GetValue(StartupAppName) != null;
        }
        catch
        {
            return false;
        }
    }

    private static void SetStartupEnabled(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, true);
            if (key == null) return;

            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(StartupAppName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(StartupAppName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry permission errors.
        }
    }
}