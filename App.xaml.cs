using System;
using System.Threading;
using System.Windows;

namespace Accidental_Close;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private AppSettings _settings = null!;
    private MouseHookService _mouseHook = null!;
    private TrayIconManager _trayIcon = null!;
    private MainWindow _mainWindow = null!;
    private ConfirmCloseWindow? _activeDialog;
    private CloseAttemptEventArgs? _pendingAttempt;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "AccidentalCloseGuard_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "Accidental Close Guard is already running in the system tray (near the clock/Wi-Fi icon).",
                "Accidental Close Guard",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settings = AppSettings.Load();

        _mouseHook = new MouseHookService(Dispatcher)
        {
            IsEnabled = _settings.IsProtectionEnabled,
            EnableCustomTitlebarFallback = _settings.EnableCustomTitlebarFallback,
            InterceptAltF4 = _settings.InterceptAltF4,
            ProtectAllApps = _settings.ProtectAllApps
        };

        foreach (string proc in _settings.ProtectedProcesses)
        {
            if (!string.IsNullOrWhiteSpace(proc))
                _mouseHook.ProtectedProcesses.Add(proc.Trim());
        }

        foreach (string proc in _settings.ExcludedProcesses)
        {
            if (!string.IsNullOrWhiteSpace(proc))
                _mouseHook.ExcludedProcesses.Add(proc.Trim());
        }

        _mouseHook.CloseAttemptDetected += MouseHook_CloseAttemptDetected;

        _trayIcon = new TrayIconManager();
        _trayIcon.SetProtectionState(_settings.IsProtectionEnabled);
        _trayIcon.OpenSettingsRequested += (_, _) => ShowMainWindow();
        _trayIcon.ToggleProtectionRequested += (_, _) => ToggleProtection();
        _trayIcon.ExitRequested += (_, _) => ExitApplication();

        _mainWindow = new MainWindow(_settings, _mouseHook, _trayIcon, ExitApplication);

        try
        {
            _mouseHook.Start();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Could not start global mouse hook: {ex.Message}",
                "Accidental Close Guard",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            ExitApplication();
            return;
        }

        if (_settings.StartMinimized)
        {
            _trayIcon.ShowBalloon("Accidental Close Guard", "Running in the background. Click this icon anytime to open settings.");
        }
        else
        {
            ShowMainWindow();
        }
    }

    private void MouseHook_CloseAttemptDetected(object? sender, CloseAttemptEventArgs e)
    {
        if (_activeDialog != null)
        {
            if (e.WindowHandle == _activeDialog.TargetWindowHandle)
                return;

            _pendingAttempt = e;
            _activeDialog.DialogResult = false;
            _activeDialog.Close();
            return;
        }

        _mouseHook.IsDialogOpen = true;
        CloseAttemptEventArgs? current = e;
        try
        {
            while (current != null)
            {
                _pendingAttempt = null;
                var dialog = new ConfirmCloseWindow(current, _settings);
                _activeDialog = dialog;
                bool shouldClose = dialog.ShowDialog() == true;
                _activeDialog = null;

                if (shouldClose)
                {
                    MouseHookService.CloseWindow(current.WindowHandle);
                }

                current = _pendingAttempt;
            }
        }
        finally
        {
            _activeDialog = null;
            _pendingAttempt = null;
            _mouseHook.IsDialogOpen = false;
        }
    }

    private void ShowMainWindow()
    {
        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void ToggleProtection()
    {
        _settings.IsProtectionEnabled = !_settings.IsProtectionEnabled;
        _settings.Save();
        _mouseHook.IsEnabled = _settings.IsProtectionEnabled;
        _trayIcon.SetProtectionState(_settings.IsProtectionEnabled);
        _mainWindow.SyncProtectionState();
    }

    private void ExitApplication()
    {
        _settings?.Save();
        _mouseHook.Dispose();
        _trayIcon.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mouseHook?.Dispose();
        _trayIcon?.Dispose();
        base.OnExit(e);
    }
}
