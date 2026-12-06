# Architecture Internals

WFS LiveWallpaper is engineered around one non-negotiable goal: **deliver smooth 4K hardware-accelerated desktop video loops while keeping idle background CPU near zero and never trapping a heavy Chromium/Electron UI in RAM.**

---

## 1. Two-Process Resource Isolation

```text
  [ WfsStudio.exe (~80 KB) + Edge WebView2 ]  <== Close Window (X) ==> 0 MB UI RAM
                    │
       JSON over Named Pipe (\\.\pipe\WfsLiveWallpaperEngine_v1)
       + Loopback TCP Fallback (127.0.0.1:47921)
                    ▼
  [ WFS-LiveWallpaper.exe (~450 KB Rust Daemon) ]  ==> Stays Resident (~98 MB Private)
       ├── WfsControllerWnd   (Win32 event loop, WTS session lock, Explorer recovery, Tray)
       ├── WfsWallpaperWnd    (Per-monitor IMFMediaEngineEx DX11 video HWND)
       ├── WfsDimWnd          (Optional WS_EX_LAYERED contrast overlay per monitor)
       └── Resource Sentinel  (Fullscreen, maximized, battery, CPU & Private RAM watcher)
```

1. **`WFS-LiveWallpaper.exe` (Always-Running Native Engine)**
   - Compiled in Rust 2021 against `windows` v0.58 (`#![windows_subsystem = "windows"]`).
   - Zero Chromium, zero Node.js, zero managed GC runtime.
   - Hosts a single-instance hidden controller window (`WfsControllerWnd`), child display surfaces (`WfsWallpaperWnd` + `WfsDimWnd`), and a branded System Tray icon (`src/tray.rs`).
2. **`WfsStudio.exe` (On-Demand Manager & Discovery UI)**
   - Thin C# WinForms host wrapping Windows' preinstalled **Microsoft Edge WebView2** runtime serving `src/WfsStudio/ui/`.
   - Closing Studio tears down WebView2 completely, dropping UI RAM consumption to **0 MB**.

---

## 2. Unified Brand Icon Pipeline Across All Layers

Every visual touchpoint embeds the custom neon-aurora WFS squircle identity (`assets/wfs-brand.ico` + `docs/assets/wfs-icon.png` + `docs/assets/wfs-logo.svg`):

| Application Layer | Mechanism |
| :--- | :--- |
| **Rust Engine PE Binary (`WFS-LiveWallpaper.exe`)** | `build.ps1` runs `PeIconStamper` (`BeginUpdateResourceW` / `UpdateResourceW` / `EndUpdateResourceW`) to stamp `RT_ICON` (`3`) + `RT_GROUP_ICON` (`14`) cleanly onto the compiled PE binary—zero `windres.exe` / `rc.exe` dependency on GNU or MSVC toolchains. |
| **Windows System Tray & Controller HWND (`src/tray.rs`, `src/main.rs`)** | Loads `include_bytes!("../docs/assets/wfs-icon.png")` via `CreateIconFromResourceEx(..., true, 0x0003_0000, 32, 32, LR_DEFAULTCOLOR)` for crisp alpha-blended rendering (with `DestroyIcon` cleanup on drop). |
| **Studio Host (`WfsStudio.exe`)** | Compiled with `csc.exe -win32icon:assets\wfs-brand.ico`, applied at runtime via `Icon.ExtractAssociatedIcon`, plus inline SVG favicon & interactive topbar badge in `src/WfsStudio/ui/index.html`. |
| **Setup & Uninstaller (`WFS-LiveWallpaper-Setup.exe`)** | Compiled with `-win32icon:assets\wfs-brand.ico` + custom anti-aliased GDI+ squircle vector emblem painted in `SetupForm`. |

---

## 3. Zero-Copy Hardware Video Pipeline (`src/media_engine.rs`)

- Initializes an `ID3D11Device` (`D3D_DRIVER_TYPE_HARDWARE | D3D11_CREATE_DEVICE_BGRA_SUPPORT`) with `ID3D10Multithread::SetMultithreadProtected(true)`.
- Binds the device to an `IMFDXGIDeviceManager` (`MFCreateDXGIDeviceManager` + `ResetDevice`) and instantiates `IMFMediaEngineEx` via `IMFMediaEngineClassFactory` in HWND rendering mode (`MF_MEDIA_ENGINE_PLAYBACK_HWND` + `MF_MEDIA_ENGINE_DXGI_MANAGER`).
- H.264, HEVC, VP9, and AV1 decode + YUV→RGB scaling execute on the GPU's fixed-function media ASICs (`Video Decode` & `Video Processing`), keeping CPU usage around `0.05%–0.7%` and keeping discrete GPUs asleep at `0%`.
- `UpdateVideoStream` recalculates normalized source crops (`Fill`) or aspect-preserving letterbox rectangles (`Fit`) on `MF_MEDIA_ENGINE_EVENT_CANPLAY` and `WM_DISPLAYCHANGE`.

---

## 4. Windows 10 & Windows 11 24H2+ Desktop Layering (`src/desktop_host.rs`)

Windows isolates the desktop icon view (`SHELLDLL_DefView`) inside Explorer's `Progman`/`WorkerW` hierarchy without an official live-background API. `desktop_host.rs` supports both desktop compositor models:

1. Sends undocumented `0x052C` to `Progman` via `SendMessageTimeoutW` (`SMTO_NORMAL`) so Explorer spawns/exposes the background layer.
2. **Windows 11 24H2+ (Raised Desktop):** Detects `SHELLDLL_DefView` living directly under `Progman`, attaches monitor windows either to the background `WorkerW` child or directly as children of `Progman` Z-ordered immediately behind `SHELLDLL_DefView`.
3. **Windows 10 / Pre-24H2:** Enumerates top-level windows to locate the classic `WorkerW` sibling placed directly behind the `WorkerW` hosting `SHELLDLL_DefView`.
4. **Explorer Crash Recovery:** Registers for `"TaskbarCreated"` (`RegisterWindowMessageW`) and automatically re-parents monitor windows behind icons whenever `explorer.exe` restarts.

---

## 5. Multi-Page Native Aggregation & Search Ranking (`src/WfsStudio/WallpaperFeedService.cs`)

Rather than wrapping cluttered web pages in iframes, `WallpaperFeedService.cs` pulls direct structured cards, thumbnails, hover `.mp4` streams, and CDN download links across **multiple pages simultaneously**:

- **Parallel Multi-Page Fetch:** `FetchFeedAsync(source, category, query, startPage, pageCount)` launches concurrent page batches (`Task.WhenAll`) across:
  - **MotionBGs** (`/{page}/`, `/4k/{page}/`, `/tag:{cat}/{page}/`, `/search?q=...&page={page}`)
  - **DesktopHut** (`/?page={page}`, `/search/{term}?page={page}` with explicit TLS 1.2 enforcement)
  - **MoeWalls** (`/page/{page}/`, `/category/{cat}/page/{page}/`, `/page/{page}/?s={query}`)
- **Infinite Scroll & Load More:** `WfsStudio` loads pages `1–3` on initial Explore open/search (`250+` wallpapers) and fetches subsequent batches (`Load More` button or bottom scroll threshold) while deduplicating across pages.
- **Typo-Tolerant Search Ranking:** Applies compound-word collapse (`"storm trooper"` → `"stormtrooper"`), transposition repair (`"strom trouper"`), and **Damerau-Levenshtein** edit-distance scoring to drop unrelated promotional/fallback cards.
- **Archive & Media Magic-Byte Importer (`src/WfsStudio/Program.cs`):** Inspects raw file headers (`PK\x03\x04`, ISO-BMFF `ftyp`, Matroska/WebM EBML) to unpack `.zip` bundles and MyLiveWallpapers `.mlw` containers automatically.

---

## 6. Re-Entrancy Safety, Non-Blocking IPC & Lock Screen Sync

- **Lock-Free Status Cache (`src/ipc.rs`):** `ping` and `status` requests return in `< 1 ms` from an `Arc<Mutex<Value>>` telemetry snapshot on the IPC background thread, completely decoupled from Win32 STA media loading. Dual transport covers `\\.\pipe\WfsLiveWallpaperEngine_v1` and `127.0.0.1:47921`.
- **STA Re-Entrancy Protection (`src/main.rs`):** `controller_wnd_proc` uses `try_borrow()` / `try_borrow_mut()` on `ENGINE_STATE` so nested COM message pumps never trigger `RefCell` panics.
- **WinRT Lock Screen Snapshot Sync (`src/lock_screen.rs`):** Since `LogonUI.exe` runs isolated inside the `Winlogon` desktop, switching wallpapers spawns a background MTA thread (`RoInitialize(RO_INIT_MULTITHREADED)`), extracts a 1920px frame via `StorageFile::GetThumbnailAsync(ThumbnailMode::VideosView, ...)`, saves `%LocalAppData%\WFS-LiveWallpaper\lockscreen_snapshot.{png|jpg}`, and applies it via `Windows.System.UserProfile.LockScreen::SetImageFileAsync`.

---

## 7. Self-Extracting Installer & Packagers (`src/WfsInstaller/Program.cs`)

`build.ps1` compiles `WFS-LiveWallpaper-Portable.zip` cleanly from an isolated staging directory and embeds it inside `WFS-LiveWallpaper-Setup.exe` via `.NET` managed resource `WfsPayload.zip`. Installing writes per-user files to `%LocalAppData%\Programs\WFS LiveWallpaper`, copies `WFS-LiveWallpaper-Uninstall.exe`, creates Start Menu & Desktop shortcuts, optionally writes `HKCU\...\Run`, and registers a native Windows **Apps & Features** uninstall entry. Packaging specs for WinGet (`manifests/wfs-live-wallpaper.yaml`) and NuGet (`manifests/WFS-LiveWallpaper.nuspec`) mirror these exact artifacts.
