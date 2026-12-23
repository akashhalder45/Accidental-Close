using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Accidental_Close;

public sealed class CloseAttemptEventArgs : EventArgs
{
    public IntPtr WindowHandle { get; init; }
    public string WindowTitle { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public string? ExecutablePath { get; init; }
}

public sealed class MouseHookService : IDisposable
{
    private static readonly HashSet<string> IgnoredClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "Windows.UI.Core.CoreWindow",
        "Xaml_WindowedPopupClass",
        "#32768", // Context menu
        "TaskListThumbnailWnd"
    };

    private readonly Dispatcher _dispatcher;
    private readonly NativeMethods.LowLevelMouseProc _hookProc;
    private readonly NativeMethods.LowLevelKeyboardProc _keyboardHookProc;
    private IntPtr _hookHandle = IntPtr.Zero;
    private IntPtr _keyboardHookHandle = IntPtr.Zero;
    private bool _suppressNextLeftButtonUp;
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;
    public bool EnableCustomTitlebarFallback { get; set; } = true;
    public bool InterceptAltF4 { get; set; } = true;
    public bool ProtectAllApps { get; set; } = true;
    public bool IsDialogOpen { get; set; }
    public HashSet<string> ProtectedProcesses { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ExcludedProcesses { get; } = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<CloseAttemptEventArgs>? CloseAttemptDetected;

    public MouseHookService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _hookProc = HookCallback;
        _keyboardHookProc = KeyboardHookCallback;
    }

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero) return;

        using Process currentProcess = Process.GetCurrentProcess();
        using ProcessModule? currentModule = currentProcess.MainModule;
        IntPtr moduleHandle = NativeMethods.GetModuleHandle(currentModule?.ModuleName);

        _hookHandle = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_MOUSE_LL,
            _hookProc,
            moduleHandle,
            0);

        if (_hookHandle == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Failed to install global mouse hook (Win32 error {error}).");
        }

        _keyboardHookHandle = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            _keyboardHookProc,
            moduleHandle,
            0);
    }

    public void Stop()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        if (_keyboardHookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHookHandle);
            _keyboardHookHandle = IntPtr.Zero;
        }
        _suppressNextLeftButtonUp = false;
    }

    public static bool CloseWindow(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !NativeMethods.IsWindow(hWnd))
            return false;

        return NativeMethods.PostMessage(hWnd, NativeMethods.WM_SYSCOMMAND, (IntPtr)NativeMethods.SC_CLOSE, IntPtr.Zero);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();

            if (msg == NativeMethods.WM_LBUTTONUP && _suppressNextLeftButtonUp)
            {
                _suppressNextLeftButtonUp = false;
                return (IntPtr)1;
            }

            if (msg == NativeMethods.WM_LBUTTONDOWN && IsEnabled)
            {
                var hookStruct = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                if (TryHandleLeftButtonDown(hookStruct.pt))
                {
                    _suppressNextLeftButtonUp = true;
                    return (IntPtr)1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsEnabled && !IsDialogOpen && InterceptAltF4)
        {
            int msg = wParam.ToInt32();
            if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
            {
                var kb = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                bool altDown = (kb.flags & NativeMethods.LLKHF_ALTDOWN) != 0;
                if (kb.vkCode == NativeMethods.VK_F4 && altDown)
                {
                    IntPtr fg = NativeMethods.GetForegroundWindow();
                    IntPtr rootHwnd = fg != IntPtr.Zero ? NativeMethods.GetAncestor(fg, NativeMethods.GA_ROOT) : IntPtr.Zero;
                    if (TryDispatchCloseAttempt(rootHwnd))
                    {
                        return (IntPtr)1;
                    }
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHookHandle, nCode, wParam, lParam);
    }

    private bool TryHandleLeftButtonDown(NativeMethods.POINT pt)
    {
        IntPtr hwnd = NativeMethods.WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero) return false;

        IntPtr rootHwnd = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
        if (rootHwnd == IntPtr.Zero || !IsCloseButtonClick(rootHwnd, pt))
            return false;

        return TryDispatchCloseAttempt(rootHwnd);
    }

    private bool TryDispatchCloseAttempt(IntPtr rootHwnd)
    {
        if (rootHwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(rootHwnd))
            return false;

        string className = NativeMethods.GetWindowClassName(rootHwnd);
        if (IgnoredClassNames.Contains(className))
            return false;

        NativeMethods.GetWindowThreadProcessId(rootHwnd, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId)
            return false;

        string processName = string.Empty;
        string? exePath = null;
        try
        {
            using Process proc = Process.GetProcessById((int)pid);
            processName = proc.ProcessName;
            if (!IsProcessProtected(processName))
                return false;

            try
            {
                exePath = proc.MainModule?.FileName;
            }
            catch
            {
                // Access denied for elevated or protected processes; title & name still work.
            }
        }
        catch
        {
            if (!ProtectAllApps)
                return false;
        }

        string title = NativeMethods.GetWindowTitle(rootHwnd);
        if (string.IsNullOrWhiteSpace(title))
        {
            title = string.IsNullOrWhiteSpace(processName) ? "Windows Application" : processName;
        }

        var args = new CloseAttemptEventArgs
        {
            WindowHandle = rootHwnd,
            WindowTitle = title,
            ProcessName = string.IsNullOrWhiteSpace(processName) ? "Application" : processName,
            ExecutablePath = exePath
        };

        _dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            CloseAttemptDetected?.Invoke(this, args);
        }));

        return true;
    }

    private bool IsProcessProtected(string processName)
    {
        if (ExcludedProcesses.Contains(processName))
            return false;

        if (!ProtectAllApps && ProtectedProcesses.Count > 0)
            return ProtectedProcesses.Contains(processName);

        return true;
    }

    private bool IsCloseButtonClick(IntPtr rootHwnd, NativeMethods.POINT pt)
    {
        IntPtr hitResult = IntPtr.Zero;
        IntPtr sent = NativeMethods.SendMessageTimeout(
            rootHwnd,
            NativeMethods.WM_NCHITTEST,
            IntPtr.Zero,
            NativeMethods.MakeLParam(pt.X, pt.Y),
            NativeMethods.SMTO_ABORTIFHUNG,
            50,
            out hitResult);

        if (sent != IntPtr.Zero && hitResult.ToInt32() == NativeMethods.HTCLOSE)
            return true;

        if (!EnableCustomTitlebarFallback)
            return false;

        int hit = hitResult.ToInt32();
        if (sent != IntPtr.Zero &&
            hit != NativeMethods.HTCLIENT &&
            hit != NativeMethods.HTCAPTION &&
            hit != NativeMethods.HTNOWHERE)
        {
            return false;
        }

        long style = NativeMethods.GetWindowLongPtr(rootHwnd, NativeMethods.GWL_STYLE);
        long exStyle = NativeMethods.GetWindowLongPtr(rootHwnd, NativeMethods.GWL_EXSTYLE);

        if ((style & NativeMethods.WS_CHILD) != 0)
            return false;

        if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
            return false;

        bool hasCaptionOrSysMenu =
            (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION ||
            (style & NativeMethods.WS_SYSMENU) != 0;

        if (!hasCaptionOrSysMenu)
            return false;

        NativeMethods.RECT rect = NativeMethods.GetVisibleWindowBounds(rootHwnd);
        uint dpi = NativeMethods.GetDpiForWindow(rootHwnd);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;

        if (rect.Width < 120 * scale || rect.Height < 60 * scale)
            return false;

        int closeWidth = (int)Math.Ceiling(48 * scale);
        int closeHeight = (int)Math.Ceiling(40 * scale);

        return pt.X >= rect.Right - closeWidth &&
               pt.X <= rect.Right &&
               pt.Y >= rect.Top &&
               pt.Y <= rect.Top + closeHeight;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}

