<p align="center">
  <img src="docs/assets/brand-banner.jpg" alt="WFS LiveWallpaper — Native 4K Desktop Motion • Zero Electron Bloat" width="100%" />
</p>

<p align="center">
  <img src="docs/assets/brand-logo-animated.gif" alt="WFS LiveWallpaper Interactive Neon Emblem & Live Telemetry Ticker" width="760" />
</p>

<h1 align="center">WFS LiveWallpaper Studio</h1>

<p align="center">
  <strong>Because your desktop deserves silky 4K motion — not a 500 MB Chromium tab secretly auditioning to heat your bedroom.</strong>
</p>

<p align="center">
  <a href="https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest/download/WFS-LiveWallpaper-Setup.exe">
    <img src="https://img.shields.io/badge/Download-WFS--LiveWallpaper--Setup.exe-00f5d4?style=for-the-badge&logo=windows&logoColor=0b0e17" alt="Download Windows Installer" />
  </a>
  <a href="#-method-2-windows-package-manager-winget">
    <img src="https://img.shields.io/badge/WinGet-HAZK.WFS--LiveWallpaper-38bdf8?style=for-the-badge&logo=windowsterminal&logoColor=white" alt="WinGet Install" />
  </a>
  <a href="#-method-3-nuget--net-cli">
    <img src="https://img.shields.io/badge/NuGet-WFS--LiveWallpaper-a855f7?style=for-the-badge&logo=nuget&logoColor=white" alt="NuGet Package" />
  </a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(incl.%2024H2%2B)-0f172a?style=flat-square&logo=windows&logoColor=00f5d4" alt="Platform: Windows 10 / 11" />
  <img src="https://img.shields.io/badge/engine-Rust%20%2B%20Media%20Foundation%20DX11-f74c00?style=flat-square&logo=rust&logoColor=white" alt="Rust + Media Foundation DX11" />
  <img src="https://img.shields.io/badge/installer%20size-~570%20KB%20(Not%20500MB!)-38bdf8?style=flat-square" alt="Tiny Installer" />
  <img src="https://img.shields.io/badge/background%20RAM-~98%20MB%20Private-10b981?style=flat-square" alt="Background RAM ~98 MB" />
  <img src="https://img.shields.io/badge/idle%20UI%20tax-0%20MB%20(Unloads%20on%20Close)-00a8e8?style=flat-square" alt="0 MB UI Tax When Closed" />
  <img src="https://img.shields.io/badge/lock%20screen-WinRT%20Snapshot%20Sync-a855f7?style=flat-square" alt="Lock Screen Snapshot Sync" />
  <a href="https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/graphs/contributors">
    <img src="https://img.shields.io/github/contributors/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio?style=flat-square&color=00f5d4" alt="Contributors" />
  </a>
  <img src="https://img.shields.io/badge/license-MIT-22c55e?style=flat-square" alt="License: MIT" />
</p>

---

## Pick Your Vibe: 3 Ridiculously Easy Ways to Install

<p align="center">
  <img src="docs/assets/install-methods-demo.gif" alt="Three Ways to Install WFS LiveWallpaper: Winget, NuGet, and Setup.exe" width="840" />
</p>

Whether you never touch a terminal, live inside PowerShell with `winget`, or bundle tools with `nuget`, setup takes less time than waiting for Chrome to restore tabs.

---

### Method 1: 1-Click Windows Installer (`Setup.exe`) — *Zero Coding Needed!*

Best for everyday Windows 10/11 humans who just want glowing desktops right now:

1. **Download [`WFS-LiveWallpaper-Setup.exe`](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest/download/WFS-LiveWallpaper-Setup.exe)** *(or browse [GitHub Releases](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases) — under `~600 KB`, smaller than a high-res meme)*.
2. **Double-click `WFS-LiveWallpaper-Setup.exe`**.
   > *SmartScreen heads-up:* If Windows says **"Windows protected your PC"**, click **More info → Run anyway** (normal for fresh open-source indie apps without a paid EV signing cert).
3. **Hit `Install WFS LiveWallpaper`** inside our dark neon installer wizard:
   - **Zero Administrator UAC prompts** — installs per-user cleanly into `%LocalAppData%\Programs\WFS LiveWallpaper`.
   - Embeds the **WFS Neon Squircle Brand Icon** onto Start Menu shortcuts, Desktop shortcut, `.exe` files, Studio window, and the System Tray.
   - Checks automatically that **Edge WebView2 Runtime** is present (preinstalled on Windows 11 & modern Windows 10).
   - Optional 1-tick **Auto-start at login** + registers cleanly in **Windows Settings → Apps → Installed Apps** for stress-free 1-click uninstall anytime.
4. **Pick a loop in WFS Studio, hit Apply, and hit `X` to close the window.** Your wallpaper keeps gliding behind your icons while the UI drops to **0 MB RAM**!

<details>
<summary><strong>Zero-Install Portable ZIP & Silent CLI Installer Flags</strong></summary>

- **Portable ZIP:** Grab **`WFS-LiveWallpaper-Portable.zip`** from [GitHub Releases](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/releases/latest), unzip anywhere (even a USB stick), and double-click **`WfsStudio.exe`**.
- **Power-User Silent Setup Flags:**
  ```powershell
  # Silent install without creating desktop shortcut or launching immediately
  .\WFS-LiveWallpaper-Setup.exe --silent --no-desktop --no-launch

  # Silent install to custom directory
  .\WFS-LiveWallpaper-Setup.exe --silent "--install-dir=D:\Apps\WFS-LiveWallpaper"

  # Silent uninstall (keep your downloaded wallpapers safe!)
  .\WFS-LiveWallpaper-Setup.exe --uninstall --silent

  # Silent uninstall + purge downloaded videos and config
  .\WFS-LiveWallpaper-Setup.exe --uninstall --silent --purge-data
  ```

</details>

---

### Method 2: Windows Package Manager (`winget`)

Prefer installing, upgrading, and uninstalling cleanly from **Windows Terminal** or **PowerShell**?

```powershell
# Install directly via WinGet (once merged into winget-pkgs)
winget install --id HAZK.WFS-LiveWallpaper -e

# Silent unattended install
winget install --id HAZK.WFS-LiveWallpaper -e --silent

# Upgrade to the newest release later
winget upgrade --id HAZK.WFS-LiveWallpaper

# Clean uninstall anytime
winget uninstall --id HAZK.WFS-LiveWallpaper
```

<details>
<summary><strong>Testing / Installing Locally Using the Repository WinGet Manifest</strong></summary>

This repo already ships a validated WinGet v1.6 manifest at [`manifests/wfs-live-wallpaper.yaml`](manifests/wfs-live-wallpaper.yaml):

```powershell
# 1. Validate the manifest syntax & SHA-256 against WinGet schema
winget validate --manifest .\manifests\wfs-live-wallpaper.yaml

# 2. Allow local manifest installs once (in an elevated terminal if needed)
winget settings --enable LocalManifestFiles

# 3. Install directly from the local YAML manifest
winget install --manifest .\manifests\wfs-live-wallpaper.yaml
```

</details>

---

### Method 3: NuGet / `.NET` Package Manager Commands

Packaging WFS LiveWallpaper for `.NET` developer workstations, toolchains, or CI pipelines? Published automatically to [GitHub Packages](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/packages) via [`manifests/WFS-LiveWallpaper.nuspec`](manifests/WFS-LiveWallpaper.nuspec):

```powershell
# 1. Register the GitHub Packages NuGet feed once (requires a GitHub PAT with read:packages)
dotnet nuget add source https://nuget.pkg.github.com/fruitsaladwindowsai-zammy/index.json `
  --name wfs-github --username YOUR_GITHUB_USER --password YOUR_GITHUB_PAT

# 2. Add package via .NET CLI
dotnet add package WFS-LiveWallpaper --version 1.0.0 --source wfs-github

# Or install directly using nuget.exe CLI
nuget install WFS-LiveWallpaper -Version 1.0.0 -Source wfs-github -OutputDirectory C:\Tools\WFS
```

<details>
<summary><strong>Pack & Test a Local `.nupkg` Bundle From Source</strong></summary>

```powershell
# 1. Compile fresh binaries into dist\ and release\
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Clippy

# 2. Pack manifests\WFS-LiveWallpaper.nuspec into a portable .nupkg archive
nuget pack manifests\WFS-LiveWallpaper.nuspec -OutputDirectory .\release

# 3. Test restoring from your local folder feed
nuget install WFS-LiveWallpaper -Source .\release -OutputDirectory "$env:TEMP\wfs-nuget-test"
```

</details>

---

## Rebranded Everywhere: One Cohesive Identity Across Every Layer

<table>
  <tr>
    <td width="160" align="center">
      <img src="docs/assets/wfs-icon.png" alt="WFS Neon Aurora Squircle App Icon" width="128" />
    </td>
    <td>
      <h3>Zero Generic White Squares Left Behind</h3>
      Our custom obsidian-glass squircle icon (<code>assets/wfs-brand.ico</code> + <code>docs/assets/wfs-logo.svg</code>) is baked into <strong>every single surface</strong> of the stack — not just a desktop shortcut:
      <ul>
        <li><strong>Rust Background Engine (<code>WFS-LiveWallpaper.exe</code>):</strong> Custom multi-res PE resource icon stamped directly via Win32 <code>UpdateResourceW</code> + embedded <code>BRAND_ICON_PNG</code> rendered crisp in the <strong>System Tray</strong> via <code>CreateIconFromResourceEx</code>.</li>
        <li><strong>WFS Studio Host (<code>WfsStudio.exe</code>):</strong> Compiled with <code>-win32icon</code>, applied to Alt-Tab / Taskbar window frames, and surfaced in the WebView2 UI favicon + floating header badge.</li>
        <li><strong>Setup &amp; Uninstaller (<code>WFS-LiveWallpaper-Setup.exe</code>):</strong> Compiled with <code>-win32icon</code> + custom anti-aliased GDI+ vector emblem inside the dark installer wizard and Windows <strong>Apps &amp; Features</strong> entry.</li>
      </ul>
    </td>
  </tr>
</table>

---

## How the System Actually Works (Under the Hood, Without the Jargon Headache)

<p align="center">
  <img src="docs/assets/architecture-flow.svg" alt="WFS LiveWallpaper Two-Process Architecture Flow" width="100%" />
</p>

Most live-wallpaper apps bundle an entire Chromium browser that stays awake **forever** behind your spreadsheets, eating `300–600+ MB` of RAM even when nobody is looking at the desktop. **WFS LiveWallpaper pulls a heist on that bloat using 5 tricks:**

### 1. The Split-Brain Two-Process Architecture
- **Process A — `WFS-LiveWallpaper.exe` *(The Chill Rust Tray Guard, ~98 MB RAM)*:** Runs silently in the background with zero Node.js, zero Electron, zero V8 garbage collector. All it does is decode video frames in hardware and hand them cleanly to Windows.
- **Process B — `WfsStudio.exe` *(The On-Demand Glass Concierge, 0 MB When Closed)*:** Uses the **Windows-preinstalled Edge WebView2** runtime so you get buttery CSS glassmorphism, multi-page browsing, search, and `.zip`/`.mlw` unpacking — **and the millisecond you click `X`, `WfsStudio.exe` + all WebView2 renderers exit completely (`0 MB` UI overhead).**

### 2. Zero-Copy Hardware Decode (`ID3D11Device` + `IMFMediaEngineEx`)
Instead of grinding CPU threads to decode 4K H.264/HEVC frames in software, [`src/media_engine.rs`](src/media_engine.rs) creates a multithreaded Direct3D 11 device (`ID3D10Multithread`), hands it to Media Foundation via `IMFDXGIDeviceManager`, and spins up `IMFMediaEngineEx` in HWND mode.
- **Result:** Your integrated GPU's dedicated **fixed-function video ASIC** (`Video Decode` / `Video Processing`) does the heavy lifting while your CPU yawns at **`0.05%–0.7%`** and your discrete gaming GPU (`RTX`) stays dead asleep at **`0%`**.

### 3. The Windows Desktop Layering Trick (`WorkerW` & Win11 24H2+ `Progman`)
<p align="center">
  <img src="docs/assets/desktop-layers-3d.jpg" alt="Exploded 3D Diagram of Windows 10 WorkerW and Windows 11 24H2+ Progman Desktop Layering" width="760" />
</p>

Windows doesn't give apps a polite *"put video behind desktop icons"* button. Worse, **Windows 11 24H2** rewrote `Progman` into a raised compositor tree that broke tons of older wallpaper tools! [`src/desktop_host.rs`](src/desktop_host.rs) speaks fluently to **both** generations:
1. Sends undocumented message `0x052C` (`SendMessageTimeoutW`) to `Progman` so Explorer ensures a background layer exists.
2. **Windows 11 24H2+ (Raised Desktop):** Locates `SHELLDLL_DefView` (your desktop icons) inside `Progman` and Z-orders our DX11 `WfsWallpaperWnd` + optional `WfsDimWnd` directly behind it.
3. **Windows 10 / Pre-24H2:** Walks top-level windows to attach cleanly inside the classic sibling `WorkerW` sandwich.
4. **Explorer Crash Immunity:** Subscribes to `TaskbarCreated` — if `explorer.exe` ever restarts, your wallpaper automatically re-parents behind icons without missing a beat.

### 4. Non-Blocking Dual IPC (`Named Pipe` + Loopback `TCP`)
[`src/ipc.rs`](src/ipc.rs) listens simultaneously on `\\.\pipe\WfsLiveWallpaperEngine_v1` and `127.0.0.1:47921`. High-frequency `ping` and `status` polls from Studio are answered in **< 1 ms** from a lock-free cached telemetry struct — zero UI freezes even while Media Foundation swaps a 4K HEVC video on the Win32 STA thread.

### 5. Multi-Page Aggregator + Typo Search + Smart Pause + Lock Screen Sync
- **Multi-Page Native Catalog Pulling:** `WallpaperFeedService.cs` scrapes **multiple pages in parallel** across **MotionBGs**, **DesktopHut**, and **MoeWalls** (`Pages 1–3` upfront → `250+` cards immediately, plus automatic **infinite scroll** & **`Load More Wallpapers`** fetching Pages `4, 5, 6...`), alongside optional **Pexels** & **Pixabay** paged video APIs.
- **Typo-Proof Search (`"strom trouper"`):** Compound-word normalization + **Damerau-Levenshtein** distance scoring filters junk fallback cards out so bad late-night spelling still finds Stormtroopers.
- **Magic-Byte `.zip` / `.mlw` Unpacker:** Sniffs `PK\x03\x04`, ISO-BMFF `ftyp`, and Matroska/WebM EBML headers inside dropped packages so `.mlw` / `.zip` loops import with one click.
- **Smart Power Sentinel (`resource_monitor.rs`):** Watches `SHQueryUserNotificationState`, active maximized/fullscreen windows, battery power state, and `WTSRegisterSessionNotification` session locks — dropping CPU & GPU video decode to **`0.0%`** the instant you open a game or maximize Chrome.
- **WinRT Lock Screen Snapshot Sync (`lock_screen.rs`):** Extracts a crisp 1920px frame (`StorageFile::GetThumbnailAsync`) whenever you switch loops and sets it via `Windows.System.UserProfile.LockScreen::SetImageFileAsync`, so your Lock Screen matches your desktop before melting into motion at unlock!

---

## Live Demos in Motion (No Hand-Waving Included)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/assets/autopause-demo.gif" alt="Smart Auto-Pause & Lock Screen Sync Demo" width="100%" />
      <br />
      <strong>Smart Auto-Pause + Lock Screen Sync</strong><br />
      <sub>Maximize a window or lock Windows and playback freezes cleanly — iGPU Video Decode &amp; CPU drop from ~14% / 0.7% straight down to <b>0.0%</b>.</sub>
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

## Real Task Manager & Studio Visual Proof

Tested live on **Windows 11** (`Intel UHD P630` iGPU + `NVIDIA Quadro RTX 5000` dGPU):

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/assets/studio-showcase.jpg" alt="WFS LiveWallpaper Studio UI Showcase" width="100%" />
      <br />
      <strong>Wallper-Inspired Studio UI Showcase</strong><br />
      <sub>Floating obsidian glass navbar, live Engine status pill, hover video previews, and native multi-page shelves from MotionBGs, DesktopHut &amp; MoeWalls.</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/assets/taskmgr-process.png" alt="Windows Task Manager Process Telemetry for WFS-LiveWallpaper" width="100%" />
      <br />
      <strong>Caught Red-Handed in Task Manager</strong><br />
      <sub>Active playback clocking <b>0.7% CPU</b>, <b>98.1 MB RAM</b>, <b>0 Mbps network</b> — lighter than three idle browser tabs.</sub>
    </td>
  </tr>
  <tr>
    <td colspan="2" align="center">
      <img src="docs/assets/taskmgr-gpu.png" alt="Windows Task Manager Intel UHD P630 GPU Telemetry Showing Auto-Pause Dip to 0%" width="68%" />
      <br />
      <strong>Proof of the Auto-Pause Cliff-Dive</strong><br />
      <sub>Intel UHD P630 fixed-function silicon runs <code>Video Decode</code> (~14%) while the RTX 5000 stays at <b>0%</b> — and watch that instant drop to <b>0%</b> the moment you maximize an app!</sub>
    </td>
  </tr>
</table>

### Measured Per-Process Telemetry

| Playback State | CPU Usage | Private RAM | Working Set | iGPU Video Decode / Proc | Discrete GPU (`RTX 5000`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Playing 1080p/4K Loop** | **0.05% – 0.7%** | **98.1 – 102.3 MB** | **118 – 122.4 MB** | **~14% – 16.8%** *(media ASIC)* | **0%** *(dead asleep)* |
| **Auto-Paused (Maximized / Fullscreen)** | **0%** | **~99.2 MB** | **~118 MB** | **0%** (`< 0.01%`) | **0%** |
| **Studio Window Closed** | **0% UI** | **0 MB UI** | **0 MB UI** | **0% compositor** | **0%** |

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
| **Installer / `dist/` Footprint** | **~570 KB Setup / ~1.3 MB dist** | ~300+ MB | ~200+ MB | ~120 – 180+ MB |

---

## Quick Start: Build, Test & Launch From Source

### Prerequisites
- **Windows 10 or Windows 11 (x64)** with **Microsoft Edge WebView2 Runtime** *(preinstalled on Windows 11)*.
- **Rust toolchain** (`stable-x86_64-pc-windows-msvc` or self-contained `stable-x86_64-pc-windows-gnu` — [`build.ps1`](build.ps1) handles both).
- **.NET Framework 4.x (`csc.exe`)** *(built into Windows)* + automatic WebView2 NuGet restore into `vendor/webview2/`.

```powershell
# Compile Studio, Rust engine (with custom WFS icons), Portable ZIP & Setup.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Clippy

# Run unit tests, Clippy, config checks & silent Setup.exe install/uninstall round-trip
powershell -ExecutionPolicy Bypass -File .\tests\RunTests.ps1

# Launch Engine + WFS Studio
powershell -ExecutionPolicy Bypass -File .\run.ps1
```

> **Automated GitHub Releases & Packages:** Every push to `master` / `main` (or any `v*` tag push like `v1.0.0`) automatically triggers [`.github/workflows/release.yml`](.github/workflows/release.yml) to compile, test, stamp icons, publish `WFS-LiveWallpaper-Setup.exe`, `WFS-LiveWallpaper-Portable.zip`, `WFS-LiveWallpaper.<version>.nupkg`, and `SHA256SUMS.txt` to **GitHub Releases**, and push the NuGet package to **GitHub Packages**.

---

## Documentation & Module Map

| Document / Module | What's Inside |
| :--- | :--- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Deep dive into D3D11 + `IMFMediaEngineEx`, Win11 24H2+ `Progman` surgery, multi-page scraping & icon pipeline |
| [CONFIGURATION.md](CONFIGURATION.md) | Complete schemas for `config.json`, `library.json`, env vars & Named-Pipe (`\\.\pipe\WfsLiveWallpaperEngine_v1`) / TCP (`47921`) IPC |
| [CONTRIBUTING.md](CONTRIBUTING.md) | PR workflow, local test commands, Winget & NuGet packaging instructions |
| [`manifests/`](manifests/wfs-live-wallpaper.yaml) | Official WinGet v1.6 manifest (`wfs-live-wallpaper.yaml`) and NuGet spec (`WFS-LiveWallpaper.nuspec`) |
| [`assets/wfs-brand.ico`](assets/wfs-brand.ico) | Multi-resolution custom WFS Neon Squircle icon embedded across PE EXEs, Tray, Studio & Setup |
| [`src/main.rs`](src/main.rs) | Single-instance Win32 event loop, monitor orchestration, dim overlay & Explorer crash recovery |
| [`src/media_engine.rs`](src/media_engine.rs) | Hardware Direct3D 11 + Media Foundation playback surface |
| [`src/desktop_host.rs`](src/desktop_host.rs) | Win10 `WorkerW` & Win11 24H2+ raised `Progman` desktop attachment |
| [`src/resource_monitor.rs`](src/resource_monitor.rs) | Fullscreen/maximized/battery/lock watchdog + Private RAM & CPU telemetry |
| [`src/lock_screen.rs`](src/lock_screen.rs) | WinRT `LockScreen::SetImageFileAsync` snapshot extractor & sync |
| [`src/tray.rs`](src/tray.rs) | Custom Win32 System Tray icon (`CreateIconFromResourceEx`) & context menu |
| [`src/WfsStudio/`](src/WfsStudio/Program.cs) | On-demand WebView2 Studio host, `.zip`/`.mlw` unpacker & multi-page feed aggregator |
| [`src/WfsInstaller/Program.cs`](src/WfsInstaller/Program.cs) | Standalone dark-themed GUI Setup `.exe` & uninstaller with Start Menu/Desktop shortcuts |
| [LICENSE](LICENSE) | MIT License |

---

## Author & Contributors

- **HAZK** ([@fruitsaladwindowsai-zammy](https://github.com/fruitsaladwindowsai-zammy)) — Creator & Maintainer (`fruitsaladzammywindowsai@gmail.com`)

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md) and the live [GitHub Contributors graph](https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio/graphs/contributors).

<p align="center">
  Made for people who love slick moving desktops — and still want 98% of their RAM back. 🚀<br />
  <sub>MIT © 2026 HAZK (<a href="https://github.com/fruitsaladwindowsai-zammy">@fruitsaladwindowsai-zammy</a>) — see <a href="LICENSE">LICENSE</a>.</sub>
</p>
