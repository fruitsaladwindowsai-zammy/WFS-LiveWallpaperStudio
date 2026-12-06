# Architecture Internals

## 1. Two-Process Resource Isolation
WFS LiveWallpaper avoids permanent browser/UI memory bloat by splitting responsibilities across two binaries:

1. **`WFS-LiveWallpaper.exe` (Always-Running Rust Engine)**
   - Compiled with `windows` v0.58 (`#![windows_subsystem = "windows"]`), ~450 KB binary.
   - Zero Chromium, zero Node.js, zero managed runtime.
   - Hosts a hidden Win32 controller window (`WfsControllerWnd`), one child `WfsWallpaperWnd` + optional `WfsDimWnd` per monitor, and a `Shell_NotifyIconW` system tray icon.

2. **`WfsStudio.exe` (On-Demand Manager UI)**
   - Hosts a single Microsoft Edge WebView2 instance rendering `src/WfsStudio/ui/`.
   - Closing the Studio window terminates `WfsStudio.exe` and all WebView2 processes, returning UI memory usage to **0 MB**.

---

## 2. Hardware-Accelerated Video Pipeline (`src/media_engine.rs`)
- Initializes an `ID3D11Device` (`D3D_DRIVER_TYPE_HARDWARE | D3D11_CREATE_DEVICE_BGRA_SUPPORT`) with `ID3D10Multithread::SetMultithreadProtected(true)`.
- Binds the device to an `IMFDXGIDeviceManager` and creates an `IMFMediaEngineEx` instance in HWND rendering mode (`MF_MEDIA_ENGINE_PLAYBACK_HWND` + `MF_MEDIA_ENGINE_DXGI_MANAGER`).
- Video decoding (H.264, HEVC, VP9, AV1) and scaling happen on the GPU's fixed-function media engines (`Video Decode` & `Video Processing`).
- `UpdateVideoStream` applies normalized source cropping (`Fill`) or letterbox destination rectangles (`Fit`) whenever a video becomes ready (`MF_MEDIA_ENGINE_EVENT_CANPLAY`) or display layout changes (`WM_DISPLAYCHANGE`).

---

## 3. Windows 10 & Windows 11 24H2+ Desktop Layering (`src/desktop_host.rs`)
Windows has no official public API to render a live video between the static wallpaper and desktop icons (`SHELLDLL_DefView`). `desktop_host.rs` handles both Windows generations:
1. Sends `0x052C` to `Progman` via `SendMessageTimeoutW`.
2. **Windows 11 24H2+ (Raised Desktop):** Looks for `SHELLDLL_DefView` directly under `Progman` and attaches either to the child `WorkerW` or directly inside `Progman` Z-ordered immediately behind `SHELLDLL_DefView`.
3. **Windows 10 / Pre-24H2:** Enumerates top-level windows to locate the `WorkerW` sibling directly behind the `WorkerW` hosting `SHELLDLL_DefView`.
4. **Explorer Recovery:** Listens for `RegisterWindowMessageW("TaskbarCreated")` and automatically rebuilds and re-attaches monitor windows if `explorer.exe` restarts.

---

## 4. Re-Entrancy Safety & Non-Blocking IPC (`src/ipc.rs`, `src/main.rs`)
- `ping` and `status` commands are served directly from a lock-protected `Arc<Mutex<Value>>` snapshot on the IPC thread in `< 1 ms`, preventing UI stalls even while Media Foundation loads a 4K video on the STA thread.
- `controller_wnd_proc` uses `try_borrow()` / `try_borrow_mut()` on `ENGINE_STATE` so re-entrant COM STA message dispatches never panic.
- Dual transport: listens on both `\\.\pipe\WfsLiveWallpaperEngine_v1` and `127.0.0.1:47921`.

---

## 5. Lock Screen Snapshot Sync (`src/lock_screen.rs`)
Because Windows isolates `LogonUI.exe` in a separate `Winlogon` desktop, third-party apps cannot draw live video directly onto the Lock Screen. When `syncLockScreen` is enabled, WFS LiveWallpaper spawns a background MTA thread (`RoInitialize(RO_INIT_MULTITHREADED)`), extracts a 1920px frame from the active video via `StorageFile::GetThumbnailAsync(ThumbnailMode::VideosView, ...)`, writes `%LocalAppData%\WFS-LiveWallpaper\lockscreen_snapshot.{png|jpg}`, and applies it via `Windows.System.UserProfile.LockScreen::SetImageFileAsync`.
