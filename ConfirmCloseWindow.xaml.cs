using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Accidental_Close;

public partial class ConfirmCloseWindow : Window
{
    private readonly AppSettings _settings;
    private readonly IntPtr _targetWindowHandle;
    private readonly DispatcherTimer _targetWatchTimer;

    public IntPtr TargetWindowHandle => _targetWindowHandle;

    public ConfirmCloseWindow(CloseAttemptEventArgs attempt, AppSettings settings)
    {
        InitializeComponent();

        _settings = settings;
        _targetWindowHandle = attempt.WindowHandle;
        PromptText.Text = $"Close {attempt.ProcessName}?";

        _targetWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _targetWatchTimer.Tick += (_, _) =>
        {
            if (!NativeMethods.IsWindow(_targetWindowHandle))
            {
                _targetWatchTimer.Stop();
                DialogResult = false;
                Close();
            }
        };
        _targetWatchTimer.Start();
        Closed += (_, _) => _targetWatchTimer.Stop();

        Loaded += (_, _) =>
        {
            if (_settings.ShowPopupNearCursor)
            {
                PositionNearCursor();
            }

            Activate();
            NoButton.Focus();
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(handle);
            }
        };
    }

    private void PositionNearCursor()
    {
        System.Drawing.Point cursor = System.Windows.Forms.Cursor.Position;
        System.Drawing.Rectangle workArea = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;

        var source = PresentationSource.FromVisual(this);
        System.Windows.Media.Matrix transform = source?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;

        System.Windows.Point cursorDip = transform.Transform(new System.Windows.Point(cursor.X, cursor.Y));
        System.Windows.Point workTopLeft = transform.Transform(new System.Windows.Point(workArea.Left, workArea.Top));
        System.Windows.Point workBottomRight = transform.Transform(new System.Windows.Point(workArea.Right, workArea.Bottom));

        double winWidth = ActualWidth > 0 ? ActualWidth : Width;
        double winHeight = ActualHeight > 0 ? ActualHeight : 110;

        double left = cursorDip.X - (winWidth / 2);
        double top = cursorDip.Y + 16;

        if (left + winWidth > workBottomRight.X)
            left = workBottomRight.X - winWidth;
        if (left < workTopLeft.X)
            left = workTopLeft.X;

        if (top + winHeight > workBottomRight.Y)
            top = cursorDip.Y - winHeight - 16;
        if (top < workTopLeft.Y)
            top = workTopLeft.Y;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = left;
        Top = top;
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
