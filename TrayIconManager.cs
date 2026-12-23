using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Accidental_Close;

public sealed class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _activeIcon;
    private readonly Icon _pausedIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _toggleItem;
    private bool _disposed;

    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? ToggleProtectionRequested;
    public event EventHandler? ExitRequested;

    public TrayIconManager()
    {
        _activeIcon = CreateShieldIcon(Color.FromArgb(37, 99, 235), Color.FromArgb(96, 165, 250), isActive: true);
        _pausedIcon = CreateShieldIcon(Color.FromArgb(107, 114, 128), Color.FromArgb(156, 163, 175), isActive: false);

        _statusItem = new ToolStripMenuItem("Protection: Active") { Enabled = false };
        _toggleItem = new ToolStripMenuItem("Pause Protection", null, (_, _) => ToggleProtectionRequested?.Invoke(this, EventArgs.Empty));
        var openItem = new ToolStripMenuItem("Open Settings", null, (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_toggleItem);
        menu.Items.Add(openItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            Text = "Accidental Close Guard - Active",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    public void SetProtectionState(bool isActive)
    {
        _notifyIcon.Icon = isActive ? _activeIcon : _pausedIcon;
        _notifyIcon.Text = isActive
            ? "Accidental Close Guard - Active"
            : "Accidental Close Guard - Paused";
        _statusItem.Text = isActive ? "Protection: Active" : "Protection: Paused";
        _toggleItem.Text = isActive ? "Pause Protection" : "Resume Protection";
    }

    public void ShowBalloon(string title, string message)
    {
        _notifyIcon.ShowBalloonTip(2500, title, message, ToolTipIcon.Info);
    }

    public System.Windows.Media.ImageSource GetAppIconSource()
    {
        var bmp = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
            _activeIcon.Handle,
            System.Windows.Int32Rect.Empty,
            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        bmp.Freeze();
        return bmp;
    }

    private static Icon CreateShieldIcon(Color fillColor, Color borderColor, bool isActive)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var path = new GraphicsPath();
        path.AddLines(new[]
        {
            new PointF(16, 2),
            new PointF(28, 6.5f),
            new PointF(28, 16),
            new PointF(22, 24.5f),
            new PointF(16, 29.5f),
            new PointF(10, 24.5f),
            new PointF(4, 16),
            new PointF(4, 6.5f)
        });
        path.CloseFigure();

        using var fillBrush = new SolidBrush(fillColor);
        using var borderPen = new Pen(borderColor, 2f);
        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);

        using var symbolPen = new Pen(Color.White, 2.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        if (isActive)
        {
            // Draw a small 'X' with a protective arc/check feel
            g.DrawLine(symbolPen, 11.5f, 11.5f, 20.5f, 20.5f);
            g.DrawLine(symbolPen, 20.5f, 11.5f, 11.5f, 20.5f);
        }
        else
        {
            // Draw pause bars
            g.DrawLine(symbolPen, 13f, 11f, 13f, 21f);
            g.DrawLine(symbolPen, 19f, 11f, 19f, 21f);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _activeIcon.Dispose();
        _pausedIcon.Dispose();
    }
}

