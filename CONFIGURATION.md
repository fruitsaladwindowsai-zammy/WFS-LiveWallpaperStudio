# Configuration & IPC Reference

## Data Directory
By default, all user data is stored under `%LocalAppData%\WFS-LiveWallpaper\`:
- `config.json` — Engine, playback, monitor, power-saving, Lock Screen, and API key settings.
- `library.json` — Saved and imported wallpaper catalog.
- `Wallpapers\` — Downloaded and imported video files.
- `lockscreen_snapshot.{png|jpg}` — Latest extracted Lock Screen frame.
- `engine.log` — Startup and error trace log from `WFS-LiveWallpaper.exe`.

Override locations via environment variables (useful for isolated testing):
- `WFS_DATA_DIR` — Override base data directory.
- `WFS_PIPE_NAME` — Override Named Pipe name (default `WfsLiveWallpaperEngine_v1`).
- `WFS_IPC_PORT` — Override loopback TCP fallback port (default `47921`).

---

## `config.json` Schema

| Field | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `syncMonitors` | `bool` | `true` | Play `globalWallpaperPath` across all monitors |
| `globalWallpaperPath` | `string` | `""` | Active wallpaper path when `syncMonitors` is `true` |
| `monitorWallpapers` | `object` | `{}` | Map of display device name (e.g. `\\.\DISPLAY1`) → file path |
| `fitMode` | `string` | `"Fill"` | `"Fill"`, `"Fit"`, or `"Stretch"` |
| `playbackRate` | `number` | `1.0` | Playback speed clamped to `[0.25, 2.0]` |
| `volume` | `number` | `0.0` | Audio volume clamped to `[0.0, 1.0]` |
| `muted` | `bool` | `true` | Mute video audio |
| `dimPercent` | `int` | `0` | Icon-readability dark overlay opacity `[0, 80]` |
| `pauseOnFullscreen` | `bool` | `true` | Auto-pause when any foreground app covers a monitor |
| `pauseOnMaximized` | `bool` | `false` | Auto-pause when the active foreground window is maximized |
| `pauseOnBattery` | `bool` | `true` | Auto-pause when `ACLineStatus == 0` |
| `pauseOnLock` | `bool` | `true` | Auto-pause on `WTS_SESSION_LOCK` |
| `syncLockScreen` | `bool` | `true` | Sync Windows Lock Screen image to a frame of the active wallpaper |
| `autoStart` | `bool` | `false` | Register `WfsLiveWallpaper` in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| `pexelsApiKey` | `string` | `""` | Optional Pexels Videos API key |
| `pixabayApiKey` | `string` | `""` | Optional Pixabay Videos API key |

---

## IPC JSON Commands
Single-line UTF-8 JSON requests/responses over `\\.\pipe\WfsLiveWallpaperEngine_v1` or `127.0.0.1:47921`:

- `{"cmd":"ping"}` → `{"ok":true,"engine":"rust-mf-dx11"}`
- `{"cmd":"status"}` → Returns `memoryMb`, `privateMb`, `cpuPercent`, `onBattery`, `userPaused`, `autoPaused`, `autoPauseReason`, `monitors[]`, and `config`
- `{"cmd":"apply","path":"C:\\...\\clip.mp4","monitor":""}` → Applies wallpaper and triggers Lock Screen sync if enabled
- `{"cmd":"pause"}` / `{"cmd":"resume"}` / `{"cmd":"toggle_pause"}`
- `{"cmd":"update_settings","config":{...}}`
- `{"cmd":"reload_config"}`
- `{"cmd":"quit"}`
