using System.Collections.Generic;
using System.Windows.Input;

namespace Accidental_Close;

public static class HotkeyHelper
{
    public static string? FormatKeyGesture(System.Windows.Input.KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (IsModifierKey(key) || key == Key.None || key == Key.DeadCharProcessed)
            return null;

        var parts = new List<string>();
        ModifierKeys mods = Keyboard.Modifiers;

        if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");

        parts.Add(FormatKeyName(key));
        return string.Join("+", parts);
    }

    public static string? FormatVirtualKeyGesture(uint vkCode)
    {
        Key key = KeyInterop.KeyFromVirtualKey((int)vkCode);
        if (IsModifierKey(key) || key == Key.None || key == Key.DeadCharProcessed)
            return null;

        var parts = new List<string>();
        if ((NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0) parts.Add("Ctrl");
        if ((NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0) parts.Add("Alt");
        if ((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0) parts.Add("Shift");
        if ((NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
            (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0) parts.Add("Win");

        parts.Add(FormatKeyName(key));
        return string.Join("+", parts);
    }

    public static string FormatMouseGesture(MouseButtonEventArgs e)
    {
        var parts = new List<string>();
        ModifierKeys mods = Keyboard.Modifiers;

        if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");

        string buttonName = e.ChangedButton switch
        {
            MouseButton.Left => "LeftClick",
            MouseButton.Right => "RightClick",
            MouseButton.Middle => "MiddleClick",
            MouseButton.XButton1 => "Mouse4",
            MouseButton.XButton2 => "Mouse5",
            _ => e.ChangedButton.ToString()
        };

        parts.Add(buttonName);
        return string.Join("+", parts);
    }

    private static bool IsModifierKey(Key key)
    {
        return key is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin;
    }

    private static string FormatKeyName(Key key)
    {
        if (key == Key.Return) return "Enter";
        if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Num" + (key - Key.NumPad0);
        return key.ToString();
    }
}
