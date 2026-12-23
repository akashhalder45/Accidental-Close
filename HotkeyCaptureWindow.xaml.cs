using System.Windows;
using System.Windows.Input;

namespace Accidental_Close;

public partial class HotkeyCaptureWindow : Window
{
    public string? SelectedHotkey { get; private set; }

    public HotkeyCaptureWindow()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewMouseDown += OnPreviewMouseDown;
        Loaded += (_, _) => Activate();
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        string? gesture = HotkeyHelper.FormatKeyGesture(e);
        if (gesture == null) return;

        SelectedHotkey = gesture;
        DialogResult = true;
        Close();
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (CancelButton.IsMouseOver && e.ChangedButton == MouseButton.Left)
            return;

        e.Handled = true;
        SelectedHotkey = HotkeyHelper.FormatMouseGesture(e);
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

