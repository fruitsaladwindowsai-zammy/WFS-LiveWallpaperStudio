<p align="center">
  <img src="docs/assets/brand-banner.jpg" alt="WFS LiveWallpaper — Native 4K Desktop Motion • Zero Electron Bloat" width="100%" />
</p>

<h1 align="center">WFS LiveWallpaper</h1>

<p align="center">
  <strong>Because your desktop deserves 4K motion — not a 500 MB Chromium tab quietly eating your laptop battery for breakfast.</strong>
</p>

<p align="center">
  <a href="https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest/download/WFS-LiveWallpaper-Setup.exe">
    <img src="https://img.shields.io/badge/Download-WFS--LiveWallpaper--Setup.exe-00f5d4?style=for-the-badge&logo=windows&logoColor=0b0e17" alt="Download Windows Installer" />
  </a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(incl.%2024H2%2B)-0f172a?style=flat-square&logo=windows&logoColor=00f5d4" alt="Platform: Windows 10 / 11" />
  <img src="https://img.shields.io/badge/engine-Rust%20%2B%20Media%20Foundation%20DX11-f74c00?style=flat-square&logo=rust&logoColor=white" alt="Rust + Media Foundation DX11" />
  <img src="https://img.shields.io/badge/installer%20size-~562%20KB%20(Zero%20Bloat)-38bdf8?style=flat-square" alt="Installer Size ~562 KB" />
  <img src="https://img.shields.io/badge/background%20RAM-~98%20MB%20Private-10b981?style=flat-square" alt="Background RAM ~98 MB" />
  <img src="https://img.shields.io/badge/idle%20UI%20tax-0%20MB%20(Unloads%20on%20Close)-00a8e8?style=flat-square" alt="0 MB UI Tax When Closed" />
  <img src="https://img.shields.io/badge/lock%20screen-WinRT%20Snapshot%20Sync-a855f7?style=flat-square" alt="Lock Screen Snapshot Sync" />
  <img src="https://img.shields.io/badge/license-MIT-22c55e?style=flat-square" alt="License: MIT" />
</p>

---

## Install in 10 Seconds (Zero Coding Needed!)

Just want cool moving wallpapers without touching a single line of code or terminal command? We got you:

1. **Download [`WFS-LiveWallpaper-Setup.exe`](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest/download/WFS-LiveWallpaper-Setup.exe)** *(or browse all files on [GitHub Releases](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases) — under `~600 KB`, smaller than a single PNG meme!)*.
2. **Double-click `WFS-LiveWallpaper-Setup.exe`.**
   > *If Windows SmartScreen pops up **"Windows protected your PC"**, click **More info → Run anyway** (standard warning for fresh open-source indie apps that don't pay yearly EV code-signing fees).*
3. **Click `Install WFS LiveWallpaper`:**
   - **No Administrator password required** — installs cleanly into your user folder (`%LocalAppData%\Programs\WFS LiveWallpaper`).
   - Adds **Start Menu** & **Desktop** shortcuts (`WFS LiveWallpaper Studio`).
   - Optional auto-start on Windows sign-in (`WFS-LiveWallpaper.exe` runs silently in your tray at `~98 MB`).
   - Registers cleanly in **Windows Settings → Apps → Installed Apps** for normal 1-click uninstall whenever you want (your downloaded wallpapers stay safe unless you opt to delete them).
4. **Pick a wallpaper, hit Apply, and close the Studio window (`X`)!** Your wallpaper keeps playing smoothly behind icons while Studio UI drops to **0 MB RAM**.

<details>
<summary><strong>📦 Install via Winget (Windows Package Manager)</strong></summary>

```powershell
# Install directly using winget:
winget install HAZK.WFS-LiveWallpaper

# Or install locally using repository manifest:
winget install --manifest .\manifests\wfs-live-wallpaper.yaml
```

</details>

<details>
<summary><strong>⚡ Install via NuGet / .NET Package Manager</strong></summary>

```powershell
# Add to a .NET application project:
dotnet add package WFS-LiveWallpaper --version 1.0.0

# Or create a local NuGet package from the built binaries:
# (requires building first with .\build.ps1)
nuget pack manifests\WFS-LiveWallpaper.nuspec -OutputDirectory C:\Tools
```

</details>

<details>
<summary><strong>Prefer Zero Installation? Use the Portable ZIP</strong></summary>

1. Download **`WFS-LiveWallpaper-Portable.zip`** from [GitHub Releases](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest).
2. Right-click → **Extract All...** anywhere (USB drive, `Downloads`, Desktop).
3. Double-click **`WfsStudio.exe`**. Done!

</details>

---

## Wait… Another Live Wallpaper App? Why This One?

Let's be honest: most desktop wallpaper apps treat your PC like it has infinite RAM and zero thermal throttling. They keep a full browser engine humming behind your spreadsheets all day, burn GPU shaders while you're in a fullscreen game, or completely vanish behind Windows 11 **24H2+'s** raised desktop compositor.

**WFS LiveWallpaper** plays by different rules — it uses a **two-process split personality**:

1. **`WFS-LiveWallpaper.exe` (~450 KB Rust Engine):** Stays chill in your system tray, feeds decoded frames straight through Direct3D 11 (`IMFMediaEngineEx`), tucks neatly behind desktop icons on both Windows 10 & Windows 11 24H2+, syncs your Lock Screen snapshot, and hits **0% CPU / 0% GPU** the millisecond you maximize Chrome or launch a game.
2. **`WfsStudio.exe` (~68 KB On-Demand Glass Studio):** A sleek Wallper-inspired browser & library UI that pulls wallpapers natively from multiple free sites, fixes your late-night typos (`"strom trouper"`? Gotcha.), unpacks `.zip` / `.mlw` bundles, and **evaporates completely out of RAM (`0 MB`) the moment you hit `X`.**

<p align="center">
  <img src="docs/assets/architecture-flow.svg" alt="WFS LiveWallpaper Two-Process Architecture Flow" width="100%" />
</p>

---

## Live Demos in Motion (No Hand-Waving Included)

> Same machine. Same 4K wallpaper loop. Watch what happens when you switch windows vs. what typical Electron wallpaper wrappers do to your RAM.

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/assets/autopause-demo.gif" alt="Smart Auto-Pause & Lock Screen Sync Demo" width="100%" />
      <br />
      <strong>Smart Auto-Pause + Lock Screen Sync</strong><br />
      <sub>Maximize an app or lock Windows and playback freezes cleanly — iGPU Video Decode &amp; CPU drop from ~14% / 0.7% straight down to <b>0.0%</b>.</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/assets/memory-vs-bloat.gif" alt="Memory Footprint Race: WFS vs Electron / Browser Wrappers" width="100%" />
      <br />
      <strong>Rust Native vs. Always-Resident UI Bloat</strong><br />
      <sub>Close WFS Studio and WebView2 packs its bags (<b>0 MB UI overhead</b>). The native Rust daemon stays put around <b>~98 MB Private RAM</b>.</sub>
    </td>
  </tr>
</table>

---

## Visual Tour & Real Task Manager Receipts

Screenshots don't lie — especially Task Manager receipts caught red-handed on Windows 11 (Intel UHD P630 iGPU + NVIDIA Quadro RTX 5000).

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/assets/studio-showcase.jpg" alt="WFS LiveWallpaper Studio UI Showcase" width="100%" />
      <br />
      <strong>Wallper-Inspired Studio UI Showcase</strong><br />
      <sub>Dark obsidian floating glass, instant hero previews, and native shelves pulled straight from MotionBGs, DesktopHut &amp; MoeWalls — zero clunky embedded webpages.</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/assets/desktop-layers-3d.jpg" alt="Exploded 3D Diagram of Windows 10 WorkerW and Windows 11 24H2+ Progman Desktop Layering" width="100%" />
      <br />
      <strong>Inside the Desktop Sandwich</strong><br />
      <sub>Hardware DX11 video sits cleanly underneath <code>WorkerW</code> (Win10) or raised <code>Progman</code> child layers (Win11 24H2+), leaving desktop icons crisp on top.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/assets/taskmgr-process.png" alt="Windows Task Manager Process Telemetry for WFS-LiveWallpaper" width="100%" />
      <br />
      <strong>Caught Red-Handed in Task Manager</strong><br />
      <sub>Active playback clocking <b>0.7% CPU</b>, <b>98.1 MB RAM</b>, <b>0 Mbps network</b>. Wait — that's smaller than three empty browser tabs.</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/assets/taskmgr-gpu.png" alt="Windows Task Manager Intel UHD P630 GPU Telemetry Showing Auto-Pause Dip to 0%" width="100%" />
      <br />
      <strong>Proof of the Auto-Pause Cliff-Dive</strong><br />
      <sub>Intel UHD P630 handles <code>Video Decode</code> (~14%) on fixed-function silicon while the RTX 5000 naps at <b>0%</b> — and notice that sharp drop to <b>0%</b> when maximized!</sub>
    </td>
  </tr>
</table>

---

## Memory Savings & Telemetry Breakdown

Measured per-process on Windows 11 (`Intel UHD P630` + `NVIDIA Quadro RTX 5000`):

| Playback State | CPU Usage | Private RAM | Working Set | iGPU Video Decode / Proc | Discrete GPU (`RTX 5000`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Playing 1080p/4K Loop** | **0.05% – 0.7%** | **98.1 – 102.3 MB** | **118 – 122.4 MB** | **~14% – 16.8%** *(media ASIC)* | **0%** *(dead asleep)* |
| **Auto-Paused (Maximized / Fullscreen)** | **0%** | **~99.2 MB** | **~118 MB** | **0%** (`< 0.01%`) | **0%** |
| **Studio Window Closed** | **0% UI** | **0 MB UI** | **0 MB UI** | **0% compositor** | **0%** |

> **Wait — why is iGPU `Video Decode` 14% while playing?**  
> Because Media Foundation + `IMFDXGIDeviceManager` bypasses CPU software decoding completely and feeds H.264/HEVC straight into your integrated GPU's dedicated hardware video decoder (`VPU`). Your CPU barely yawns (`0.05%–0.7%`), your discrete gaming/workstation GPU stays at **0%**, and even that `14%` iGPU dip drops to **0%** the second a maximized window covers the screen.

### How It Stacks Up

| Feature / Metric | **WFS LiveWallpaper** | **Wallpaper Engine** ($3.99) | **Lively Wallpaper** (Free) | **Electron / CEF Apps** |
| :--- | :--- | :--- | :--- | :--- |
| **Background Core** | **Rust + Media Foundation DX11** | C++ Native Engine | .NET + WinUI 3 + `mpv`/WebView | Bundled Chromium + Node.js |
| **Playing RAM Footprint** | **~98 – 102 MB Private** | ~100 – 150 MB | ~200 – 350+ MB | ~300 – 600+ MB |
| **Closed-UI Overhead** | **0 MB** *(process exits cleanly)* | Minimal tray helper | WinUI 3 / helper footprint | ~150 – 300+ MB resident |
| **CPU (Playing / Paused)** | **0.05% – 0.7% / 0%** | < 1 – 3% / ~0% | Low idle w/ periodic spikes | ~1 – 5%+ |
| **Fullscreen / Maximized Pause** | **Instant (0% CPU & GPU)** | Instant | Configurable | Manual or delayed |
| **Win11 24H2+ `Progman`** | **Native raised-desktop aware** | Supported | Supported | Hit-or-miss |
| **Lock Screen Sync** | **Auto Snapshot Sync (WinRT)** | Snapshot override | Not built-in | Not built-in |
| **Total `dist/` Size** | **~1.3 MB** *(uses OS WebView2)* | ~300+ MB | ~200+ MB | ~120 – 180+ MB |

---

## Features Built for Actual Humans

### 1. Native Multi-Site Aggregator + Typo-Proof Search
Tired of wallpaper "apps" that are just lazy iframes full of popups? **`WfsStudio.exe`** parses feeds natively into one dark glassmorphic browser:
- **Zero-API-Key Free Sources Built Right In:**
  - **MotionBGs** — 4K/HD live loops with hover video previews and direct CDN downloads.
  - **DesktopHut** — Trending, category feeds, search, and clean MP4/thumbnail extraction.
  - **MoeWalls** — Anime, ultrawide, and atmospheric 4K collections.
- **Optional Stock Video Power-Up:** Drop your free **Pexels** or **Pixabay** Video API key into Settings for stock cinematic loops.
- **Typo-Tolerant Search That Actually Understands You:** Combines compound-word normalization (`"storm trooper"` → `"stormtrooper"`), typo/transposition repair (`"strom trouper"` → `"stormtrooper"`), and **Damerau-Levenshtein** relevance scoring — so bad spelling finds Stormtroopers instead of random filler cards.

### 2. Bring Your Own Loops (`.mp4`, `.mov`, `.webm`, `.mkv`, `.zip`, `.mlw`)
- Drag in local videos or paste a direct `.mp4` URL straight into **My Media**.
- **Magic-Byte `.zip` & `.mlw` Extraction:** Don't bother hunting for WinRAR. Drop a `.zip` bundle or MyLiveWallpapers `.mlw` package and the importer sniffs magic headers (`PK\x03\x04`, ISO-BMFF `ftyp`, Matroska/WebM EBML) to unpack and apply the video in one click.
- *(Note: `mylivewallpapers.com` enforces an anti-bot HTTP challenge on automated scrapers, so we play fair and include a **`Browse MyLiveWallpapers.com ↗`** shortcut inside the Import modal for effortless 1-click local package import.)*

### 3. Windows Lock Screen Snapshot Sync
Windows locks `LogonUI.exe` inside a secure desktop session where third-party live video isn't allowed. Rather than brittle `Winlogon` hacks, **`lock_screen.rs`** does it the clean OS-native way:
- Every time you apply or swap a live wallpaper, it extracts a crisp high-resolution frame (up to `1920px` via `StorageFile::GetThumbnailAsync`) and registers it via `Windows.System.UserProfile.LockScreen::SetImageFileAsync`.
- Result: your lock screen matches your vibe at boot, then melts straight into live motion the moment you sign in. *(Toggleable under **Settings → Sync Windows Lock Screen with active wallpaper snapshot**.)*

### 4. Multi-Monitor, Scaling & Power Guardian
- **Multi-Monitor Modes:** Span one loop across all displays, mirror it, or run independent wallpapers per screen.
- **Hardware Scaling:** `Fill` (center-crop), `Fit` (preserve aspect ratio), and `Stretch` rendered cleanly via `IMFMediaEngineEx::UpdateVideoStream`.
- **Desktop Comfort Controls:** Playback speed (`0.25x`–`1.50x`), icon-contrast dim overlay (`0%–75%` via `WS_EX_LAYERED`), volume & mute toggle.
- **Smart Sentinel:** Automatically pauses playback on fullscreen apps, maximized windows, battery power, or session lock (`WTSRegisterSessionNotification`), plus native Explorer crash recovery and optional startup registration (`HKCU\...\Run`).

---

## Quick Start: Build, Test & Launch

### Prerequisites
- **Windows 10 or Windows 11 (x64)** with **Microsoft Edge WebView2 Runtime** *(preinstalled on Windows 11)*.
- **Rust toolchain** (`stable-x86_64-pc-windows-msvc` or self-contained `stable-x86_64-pc-windows-gnu` — [build.ps1](build.ps1) detects both automatically).
- **.NET Framework 4.x (`csc.exe`)** *(built into Windows)* + bundled WebView2 assemblies under `vendor/webview2/`.

### Build Everything (Including `Setup.exe`)
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Clippy
```
This compiles and packages:
- `dist\WFS-LiveWallpaper.exe` — Native Rust + Direct3D 11 background engine
- `dist\WfsStudio.exe` — On-demand Glass Studio UI + WebView2 runtime bindings (`dist\ui\`)
- `release\WFS-LiveWallpaper-Setup.exe` — Standalone 1-click Windows GUI Setup & Uninstaller (`~562 KB`)
- `release\WFS-LiveWallpaper-Portable.zip` — Extract-anywhere portable bundle

> **Automated GitHub Releases:** Every push to `master` / `main` (or any `v*` tag push like `v1.0.0`) automatically runs [`.github/workflows/release.yml`](.github/workflows/release.yml) to compile, test, and publish `WFS-LiveWallpaper-Setup.exe`, `WFS-LiveWallpaper-Portable.zip`, and `SHA256SUMS.txt` straight to **GitHub Releases**!

### Run Tests & Launch
```powershell
# Run config, search relevance, Clippy lints, and Rust unit tests
powershell -ExecutionPolicy Bypass -File .\tests\RunTests.ps1

# Fire up the engine + Studio UI
powershell -ExecutionPolicy Bypass -File .\run.ps1
```

---

## Documentation & Under the Hood

Want the nerd-level details (D3D11 shared texture pipelines, Win11 `Progman` Z-order surgery, Named Pipe JSON schemas, or hotkey tricks)? Crack these open:

| Document / Module | What's Inside |
| :--- | :--- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Deep dive into `IMFMediaEngineEx` + `IMFDXGIDeviceManager`, Win11 24H2+ `Progman` layering, IPC & Lock Screen sync |
| [CONFIGURATION.md](CONFIGURATION.md) | Complete schemas for `config.json`, `library.json`, environment variables, and Named-Pipe (`\\.\pipe\WfsLiveWallpaperEngine_v1`) / TCP fallback (`127.0.0.1:47921`) |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Guidelines for contributions, local setup, coding standards, Winget & NuGet packaging |
| [src/main.rs](src/main.rs) | Single-instance Win32 event loop, monitor orchestration, dim overlay, and Explorer restart recovery |
| [src/media_engine.rs](src/media_engine.rs) | Hardware Direct3D 11 + Media Foundation playback surface |
| [src/desktop_host.rs](src/desktop_host.rs) | Win10 `WorkerW` & Win11 24H2+ raised `Progman` desktop attachment |
| [src/resource_monitor.rs](src/resource_monitor.rs) | Fullscreen/maximized/battery/lock watchdog + Private RAM & CPU telemetry |
| [src/lock_screen.rs](src/lock_screen.rs) | WinRT `LockScreen::SetImageFileAsync` snapshot extractor & sync |
| [src/ipc.rs](src/ipc.rs) | Lock-free status cache + Named-Pipe & loopback TCP server |
| [src/WfsStudio/Program.cs](src/WfsStudio/Program.cs) | On-demand WebView2 Studio host, `.zip`/`.mlw` magic-byte unpacker & native wallpaper aggregator |
| [src/WfsInstaller/Program.cs](src/WfsInstaller/Program.cs) | Standalone dark-themed GUI Setup `.exe` & uninstaller with Start Menu/Desktop shortcuts |
| [.github/workflows/release.yml](.github/workflows/release.yml) | Automated Windows release workflow publishing `Setup.exe`, Portable ZIP & checksums |
| [LICENSE](LICENSE) | MIT License |

---

## Author & Contributors

- **HAZK** ([@fruitsaladwindowsai-zammy](https://github.com/fruitsaladwindowsai-zammy)) — Creator & Maintainer (`fruitsaladzammywindowsai@gmail.com`)

Contributions, bug reports, and pull requests are welcome! Please review our [Contributing Guidelines](CONTRIBUTING.md) before submitting an issue or pull request against `master`.

---

<p align="center">
  Made for people who love slick moving desktops — and still want 98% of their RAM back. 🚀<br />
  <sub>MIT © 2026 HAZK (<a href="https://github.com/fruitsaladwindowsai-zammy">@fruitsaladwindowsai-zammy</a>) — see <a href="LICENSE">LICENSE</a>.</sub>
</p>
