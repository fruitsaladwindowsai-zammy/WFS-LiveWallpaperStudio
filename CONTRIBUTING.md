# Contributing to WFS LiveWallpaper

First off, thank you for taking the time to contribute! **WFS LiveWallpaper** is built to give Windows users a stunning 4K motion desktop without sacrificing 500+ MB of RAM to Electron or browser wrappers. 

Whether you're fixing a bug, optimizing GPU video decode, adding a new wallpaper feed source, or improving documentation, your help is deeply appreciated.

---

## Code of Conduct

By participating in this project, you agree to maintain a welcoming, respectful, and constructive environment for everyone.

---

## How Can I Contribute?

### 1. Reporting Bugs & Suggesting Features
- **Search existing issues** first to avoid duplicates.
- Open a GitHub Issue with clear steps to reproduce, Windows version (e.g. Windows 11 24H2), GPU model, and logs from `%LocalAppData%\WFS-LiveWallpaper\engine.log` if applicable.

### 2. Proposing New Features or Architecture Changes
- For major changes, please open an issue first to discuss what you would like to change.

---

## Development Setup

### Prerequisites
- **Windows 10 or 11 (x64)**
- **Rust toolchain** (`stable-x86_64-pc-windows-msvc` or GNU)
- **.NET Framework 4.x (`csc.exe`)** (preinstalled on Windows)
- **Microsoft Edge WebView2 Runtime** (preinstalled on Windows 11)

### Cloning & Building Locally
```powershell
git clone https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio.git
cd WFS-LiveWallpaperStudio

# Build binaries, portable ZIP, and 1-click Setup installer
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Clippy

# Run unit tests, config validation, and lints
powershell -ExecutionPolicy Bypass -File .\tests\RunTests.ps1

# Run the live application (Rust engine + Studio UI)
powershell -ExecutionPolicy Bypass -File .\run.ps1
```

---

## Repository Structure

- `src/main.rs` — Win32 single-instance message loop & monitor orchestration.
- `src/media_engine.rs` — Direct3D 11 + Media Foundation hardware video decoder (`IMFMediaEngineEx`).
- `src/desktop_host.rs` — Win10 `WorkerW` & Win11 24H2+ `Progman` desktop attachment.
- `src/resource_monitor.rs` — Fullscreen/maximized/battery watchdog & telemetry.
- `src/lock_screen.rs` — WinRT Lock Screen snapshot sync (`LockScreen::SetImageFileAsync`).
- `src/ipc.rs` — Named Pipe (`\\.\pipe\WfsLiveWallpaperEngine_v1`) & TCP IPC server.
- `src/WfsStudio/` — C# WinForms + WebView2 glassmorphic Studio UI and native wallpaper feeds.
- `src/WfsInstaller/` — Standalone dark GUI Setup and uninstaller executable.

---

## Pull Request Process

1. **Fork the repo** and create your branch from `master` (`git checkout -b feature/my-new-feature`).
2. **Make your changes** adhering to the project's zero-bloat, high-performance Rust & C# design.
3. **Run all tests & checks** (`.\tests\RunTests.ps1` and `cargo clippy`).
4. **Commit your changes** with clear commit messages.
5. **Push to your fork** and submit a Pull Request against `master` with a clear description of what problem it solves.

---

## Installing & Managing via NuGet & Winget

### NuGet Package Manager
WFS LiveWallpaper core utilities and engine wrappers can be referenced or packaged for .NET projects:
```powershell
# Install NuGet package (if published to nuget.org)
dotnet add package WFS-LiveWallpaper --version 1.0.0
```
*(For local development, NuGet packages are restored from `vendor/` or local package feeds.)*

### Windows Package Manager (`winget`)
You can install WFS LiveWallpaper locally or via the Windows Package Manager manifest:
```powershell
# Install WFS LiveWallpaper using winget (once published to the official winget-pkgs repository)
winget install HAZK.WFS-LiveWallpaper

# Or install locally from your built installer manifest:
winget install --manifest .\manifests\wfs-live-wallpaper.yaml
```

---

<p align="center">
  <sub>MIT © 2026 HAZK (<a href="https://github.com/fruitsaladwindowsai-zammy">@fruitsaladwindowsai-zammy</a>)</sub>
</p>
