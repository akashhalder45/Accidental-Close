using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Accidental_Close;

public sealed class AppSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AccidentalClose");

    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    public bool IsProtectionEnabled { get; set; } = true;
    public bool EnableCustomTitlebarFallback { get; set; } = true;
    public bool InterceptAltF4 { get; set; } = true;
    public bool ShowPopupNearCursor { get; set; } = false;
    public bool StartMinimized { get; set; } = false;
    public bool RunAtStartup { get; set; } = false;
    public string ActiveSection { get; set; } = "Home";
    public string ConfirmationMode { get; set; } = "ClickOnly";
    public List<string> ConfirmHotkeys { get; set; } = new() { "Ctrl+Y" };
    public List<string> CancelHotkeys { get; set; } = new() { "Ctrl+N" };
    public double WindowWidth { get; set; } = 560;
    public double WindowHeight { get; set; } = 525;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool ProtectAllApps { get; set; } = true;
    public List<string> ProtectedProcesses { get; set; } = new();
    public List<string> ExcludedProcesses { get; set; } = new();

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            // Return defaults if settings file is unreadable.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore persistence errors.
        }
    }
}
