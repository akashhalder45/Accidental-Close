# Accidental Close

A lightweight Windows utility that prevents you from accidentally closing apps by intercepting window close (`X`) button clicks and `Alt+F4` with a quick confirmation prompt.

## Features

- **Close-Button & `Alt+F4` Interception:** Intercepts clicks on window close (`X`) buttons (with custom titlebar fallback) and `Alt+F4` keystrokes before an app closes.
- **App Filtering:** Protect all apps by default, or configure **Protected** and **Excluded** process lists.
- **Flexible Confirmation:** Confirm or cancel with a click or customizable hotkeys (default: `Ctrl+Y` to confirm, `Ctrl+N` to cancel), with an option to show the popup near your cursor.
- **System Tray & Startup:** Runs quietly in the Windows system tray with options to **Start Minimized** and **Run at Windows Startup**.
- **Persistent Settings:** Automatically saves your preferences, hotkeys, and app lists.
- **Ultra-Lite:** ~0.22 MB single-file `.exe` with low background memory usage.

## Requirements

- Windows 10 / Windows 11 (x64)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

## Usage

1. Download `Download/AccidentalClose.exe`.
2. Double-click to run—it will sit in your system tray.
3. Click the tray icon to open settings, toggle protection, customize hotkeys, or manage protected/excluded apps.
