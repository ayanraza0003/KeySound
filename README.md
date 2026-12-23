# KeySound

**KeySound** is a native Windows desktop application that lets you assign custom sounds and individual volume levels to every physical key on your keyboard, with low-latency global playback across all applications.

Built with **C# / .NET 8**, **WPF**, and **NAudio**.

![KeySound — Keyboard Studio](docs/screenshots/keyboard-studio.png)

---

## Download (Windows 10 / 11)

No `.NET` installation is required—download and run directly from the [**Latest Release**](https://github.com/ayanraza0003/KeySound/releases/latest):

- **Windows Installer (recommended):** Download **`KeySound-Setup-x.y.z.exe`** from [Latest Releases](https://github.com/ayanraza0003/KeySound/releases/latest) for Start Menu & Desktop shortcuts and clean uninstallation.
- **Portable (no install):** Download **`KeySound-x.y.z-win-x64-portable.zip`**, extract it, and double-click `KeySound.exe`.

> **Note about Windows SmartScreen:** Because this open-source app is not signed with a paid code-signing certificate, Windows may show *"Windows protected your PC"* on first launch. Click **More info** → **Run anyway** to proceed.

---

## Features

- **Full-Size Interactive ANSI Keyboard**
  - Complete 104-key layout including function row (`Esc`, `F1`–`F12`), number row, QWERTY rows, modifiers (distinguishing Left/Right Shift, Ctrl, Alt, Win), navigation cluster, arrow keys, and numeric keypad (`NumLock`, `NumpadEnter`, etc.).
  - Click any key to view or edit its sound and volume; physically pressed keys highlight live.
- **Individual Sound & Volume Control**
  - Assign different sounds to individual keys or reuse the same sound across multiple keys.
  - Adjust **Per-Key Volume** (`0–100%`) alongside **Master Volume** (`0–100%`).
  - Mute specific keys (`None (Silent)`) or set a profile fallback sound for unassigned keys.
- **Sound Library**
  - Includes 6 built-in starter sounds (*Soft Click*, *Mechanical Tap*, *Deep Thock*, *Glass Ping*, *Typewriter Return*, *Delete Click*).
  - Import external audio files (`.wav`, `.mp3`, `.m4a`, `.wma`, `.aac`, `.aiff`) via file picker or drag-and-drop.
  - Preview, search, assign to selected key, apply to all keys, or remove imported sounds.
- **Low-Latency Audio & Global Detection**
  - Pre-decodes and resamples cached clips to `44.1 kHz` stereo IEEE float for glitch-free overlapping playback via event-driven WASAPI (`NAudio`).
  - Non-blocking native Win32 low-level keyboard hook (`WH_KEYBOARD_LL`) works globally across Chrome, VS Code, Notepad, Discord, games, and other apps without delaying typing.
  - Handles audio output device selection and automatic recovery when default playback devices change.
- **Profiles & Windows Integration**
  - Create, activate, rename, duplicate, delete, import, and export keyboard profiles (`.json`).
  - System tray icon with quick mute/enable toggle, customizable global hotkey (default `Ctrl + Alt + K`), optional key-repeat filtering, and optional **Start with Windows** / **Minimize or Close to Tray** integration.
  - Battery & privacy conscious: closing while **unmuted** keeps key sounds running in the tray; closing while **muted** exits completely, and muting immediately unhooks the global keyboard hook and stops the WASAPI audio stream.

---

## Screenshots

| Dashboard | Sound Library |
| :---: | :---: |
| ![Dashboard](docs/screenshots/dashboard.png) | ![Sound Library](docs/screenshots/sound-library.png) |

| Profiles | Keyboard Studio |
| :---: | :---: |
| ![Profiles](docs/screenshots/profiles.png) | ![Keyboard Studio](docs/screenshots/keyboard-studio.png) |

---

## Privacy

KeySound processes key events strictly in memory to resolve physical key IDs and trigger assigned audio clips. It **never** logs typed text, stores keystroke histories, or sends data over the network.

---

## Getting Started

### Prerequisites

- Windows 10 or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (for building from source)

### Run from Source

```powershell
dotnet run --project KeySound.csproj
```

### Build & Test

```powershell
dotnet build KeySound.sln -c Release
dotnet test KeySound.sln
```

### Publish Standalone Executable & Windows Installer

```powershell
.\scripts\build-release.ps1 -Version 1.0.3
```

This runs all tests, publishes a self-contained single-file executable under `publish\win-x64\`, creates a portable `.zip`, and compiles `KeySound-Setup-1.0.3.exe` via Inno Setup 6 (`installer\KeySound.iss`).

---

## Project Structure

```text
KeySound/
├── App.xaml / App.xaml.cs          # Application theme resources, single-instance guard & startup
├── MainWindow.xaml / .cs           # Navigation shell, header status & tray integration
├── AudioPlayback.cs                # WASAPI mixer, device switching & cached sound playback
├── KeyboardListener.cs             # WH_KEYBOARD_LL global hook & repeat/modifier tracker
├── Assets/KeySound.ico             # Multi-resolution application & installer icon
├── Models/                         # Settings, SoundItem, KeyboardProfile & 104-key KeyCatalog
├── Services/                       # Controller, SoundLibrary, Profile, Settings & Tray services
├── Views/                          # Dashboard, Keyboard, Sounds, Profiles, Settings & About UI
├── installer/KeySound.iss          # Inno Setup 6 Windows installer script
├── scripts/build-release.ps1       # Automated test, publish, zip & installer build script
└── tests/KeySound.Tests/           # xUnit tests for key mapping, persistence, profiles & UI
```

User settings, imported sound files, and profiles are stored locally in `%LocalAppData%\KeySound`.

## License

Licensed under the [MIT License](LICENSE).
