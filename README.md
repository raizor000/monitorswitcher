# Monitor Switcher

A lightweight Windows utility for quickly switching between monitor configurations.

## Features

- **Monitor Presets** — Save and switch display configurations (resolution, layout, primary monitor, and enabled/disabled displays)
- **Drag & Drop Layout Editor** — Rearrange monitors directly on the layout preview with automatic edge snapping
- **Global Hotkeys** — Assign keyboard shortcuts to apply presets instantly from anywhere
- **CLI Support** — Switch presets from scripts, shortcuts, or Stream Deck (`--preset`, `--list`, `--help`)
- **Preset Import / Export** — Back up or transfer your presets as JSON files
- **System Tray Integration** — Runs quietly in the tray with a quick-switch menu
- **Autostart** — Optional launch on Windows startup (`--minimized`)
- **Themes & Localization** — Dark/Light themes and 8 languages (`en`, `ru`, `zh`, `de`, `fr`, `es`, `pt`, `ro`)
- **Update Checker** — Check for new GitHub releases directly from Settings

## Installation

1. Download `MonitorSwitcher.exe` from [Releases](https://github.com/raizor000/monitorswitcher/releases).
2. Run the executable — no installation required.

### Requirements

- Windows (x64)
- [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)

## CLI Usage

```text
MonitorSwitcher.exe --help              Show help
MonitorSwitcher.exe --list              List saved presets
MonitorSwitcher.exe --preset "Work"     Apply preset by name or ID
MonitorSwitcher.exe --minimized         Start minimized to tray
```

## Configuration

Presets and settings are stored in:

```text
%APPDATA%\MonitorSwitcher\config.json
```

## Building from Source

```powershell
dotnet build
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
