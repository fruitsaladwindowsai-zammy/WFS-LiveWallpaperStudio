#![windows_subsystem = "windows"]

mod config;
mod desktop_host;
mod ipc;
mod lock_screen;
mod media_engine;
mod resource_monitor;
mod tray;

use config::{sync_auto_start_registry, AppConfig, VideoFitMode};
use desktop_host::{
    attach_to_desktop, enumerate_monitors, find_desktop_target, place_below_in_parent, MonitorInfo,
};
use ipc::{start_ipc_server, IpcEnvelope, WM_WFS_IPC_REQUEST};
use media_engine::{MediaPlayer, SharedDx11, WM_WFS_MEDIA_READY};
use resource_monitor::{ResourceMonitor, TelemetrySnapshot};
use serde_json::{json, Value};
use std::cell::RefCell;
use std::rc::Rc;
use std::sync::{mpsc, Arc, Mutex};
use tray::{
    TrayIcon, IDM_OPEN_STUDIO, IDM_QUIT, IDM_RELOAD, IDM_TOGGLE_MUTE, IDM_TOGGLE_PAUSE, WM_WFS_TRAY,
};
use windows::core::{w, PCWSTR};
use windows::Win32::Foundation::{
    CloseHandle, GetLastError, ERROR_ALREADY_EXISTS, HWND, LPARAM, LRESULT, WPARAM,
};
use windows::Win32::Graphics::Gdi::{CreateSolidBrush, HBRUSH};
use windows::Win32::Media::MediaFoundation::MFShutdown;
use windows::Win32::System::Com::{CoInitializeEx, CoUninitialize, COINIT_APARTMENTTHREADED};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::System::RemoteDesktop::{
    WTSRegisterSessionNotification, WTSUnRegisterSessionNotification, NOTIFY_FOR_THIS_SESSION,
};
use windows::Win32::System::Threading::CreateMutexW;
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::{
    CreateWindowExW, DefWindowProcW, DestroyWindow, DispatchMessageW, GetMessageW, PostMessageW,
    PostQuitMessage, RegisterClassExW, RegisterWindowMessageW, SetLayeredWindowAttributes,
    SetTimer, ShowWindow, TranslateMessage, CS_HREDRAW, CS_VREDRAW, LWA_ALPHA, MSG, SW_HIDE,
    SW_SHOW, WM_APP, WM_COMMAND, WM_DESTROY, WM_DISPLAYCHANGE, WM_LBUTTONDBLCLK, WM_RBUTTONUP,
    WM_TIMER, WM_WTSSESSION_CHANGE, WNDCLASSEXW, WS_CHILD, WS_CLIPSIBLINGS, WS_EX_LAYERED,
    WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, WS_EX_TRANSPARENT, WS_POPUP,
};

const WM_WFS_INIT_MONITORS: u32 = WM_APP + 1;

const TIMER_WATCHDOG_ID: usize = 1;
const WTS_SESSION_LOCK: u32 = 0x7;
const WTS_SESSION_UNLOCK: u32 = 0x8;

struct MonitorSlot {
    info: MonitorInfo,
    video_hwnd: HWND,
    dim_hwnd: HWND,
    player: MediaPlayer,
}

struct EngineState {
    cfg: AppConfig,
    shared_dx11: SharedDx11,
    controller_hwnd: HWND,
    slots: Vec<MonitorSlot>,
    user_paused: bool,
    last_lock_screen_source: String,
    resource_monitor: ResourceMonitor,
    telemetry: TelemetrySnapshot,
    tray: Option<TrayIcon>,
    ipc_rx: mpsc::Receiver<IpcEnvelope>,
    status_cache: Arc<Mutex<Value>>,
    taskbar_created_msg: u32,
}

thread_local! {
    static ENGINE_STATE: RefCell<Option<Rc<RefCell<EngineState>>>> = const { RefCell::new(None) };
}

impl EngineState {
    fn rebuild_monitors(&mut self) {
        for slot in self.slots.drain(..) {
            drop(slot.player);
            unsafe {
                if !slot.dim_hwnd.0.is_null() {
                    let _ = DestroyWindow(slot.dim_hwnd);
                }
                if !slot.video_hwnd.0.is_null() {
                    let _ = DestroyWindow(slot.video_hwnd);
                }
            }
        }

        let Some(target) = find_desktop_target() else {
            return;
        };
        let monitors = enumerate_monitors();
        let hinst: windows::Win32::Foundation::HINSTANCE =
            unsafe { GetModuleHandleW(None).unwrap_or_default().into() };

        for (idx, mon) in monitors.into_iter().enumerate() {
            let video_hwnd = unsafe {
                CreateWindowExW(
                    WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT,
                    w!("WfsWallpaperWnd"),
                    w!("WFS Wallpaper"),
                    WS_CHILD | WS_CLIPSIBLINGS,
                    0,
                    0,
                    100,
                    100,
                    target.parent_hwnd,
                    None,
                    hinst,
                    None,
                )
            };
            let Ok(video_hwnd) = video_hwnd else {
                continue;
            };
            attach_to_desktop(video_hwnd, target, mon.screen_rect);

            let dim_hwnd = unsafe {
                CreateWindowExW(
                    WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_LAYERED,
                    w!("WfsDimWnd"),
                    w!("WFS Dim"),
                    WS_CHILD | WS_CLIPSIBLINGS,
                    0,
                    0,
                    100,
                    100,
                    target.parent_hwnd,
                    None,
                    hinst,
                    None,
                )
            }
            .unwrap_or_default();

            if !dim_hwnd.0.is_null() {
                attach_to_desktop(dim_hwnd, target, mon.screen_rect);
                place_below_in_parent(video_hwnd, dim_hwnd);
            }

            if let Ok(player) =
                MediaPlayer::new(&self.shared_dx11, video_hwnd, self.controller_hwnd, idx)
            {
                self.slots.push(MonitorSlot {
                    info: mon,
                    video_hwnd,
                    dim_hwnd,
                    player,
                });
            }
        }

        self.apply_config_to_slots();
    }

    fn apply_config_to_slots(&mut self) {
        let fit = VideoFitMode::parse(&self.cfg.fit_mode);
        let alpha = ((self.cfg.dim_percent.clamp(0, 80) as f64 / 100.0) * 255.0).round() as u8;

        for slot in &mut self.slots {
            let mut source = self
                .cfg
                .wallpaper_for_monitor(&slot.info.device_name)
                .unwrap_or_default();
            if !source.is_empty()
                && !source.starts_with("http://")
                && !source.starts_with("https://")
                && !std::path::Path::new(&source).exists()
            {
                source.clear();
            }
            let _ = slot.player.set_source(&source);
            slot.player.apply_settings(
                fit,
                self.cfg.playback_rate,
                self.cfg.volume,
                self.cfg.muted,
            );
            slot.player.set_user_paused(self.user_paused);

            unsafe {
                if !slot.dim_hwnd.0.is_null() {
                    if alpha > 0 && !source.is_empty() {
                        let _ = SetLayeredWindowAttributes(
                            slot.dim_hwnd,
                            windows::Win32::Foundation::COLORREF(0),
                            alpha,
                            LWA_ALPHA,
                        );
                        let _ = ShowWindow(slot.dim_hwnd, SW_SHOW);
                    } else {
                        let _ = ShowWindow(slot.dim_hwnd, SW_HIDE);
                    }
                }
            }
        }
        self.update_tray_tooltip();
        self.refresh_status_cache();

        if self.cfg.sync_lock_screen {
            if let Some(first_src) = self
                .slots
                .iter()
                .map(|s| s.player.current_source().to_string())
                .find(|s| !s.is_empty())
            {
                if first_src != self.last_lock_screen_source {
                    self.last_lock_screen_source = first_src.clone();
                    lock_screen::sync_lock_screen_in_background(first_src);
                }
            }
        }
    }

    fn build_status_json(&self) -> Value {
        let mons: Vec<Value> = self
            .slots
            .iter()
            .map(|s| {
                json!({
                    "deviceName": s.info.device_name,
                    "width": s.info.screen_rect.right - s.info.screen_rect.left,
                    "height": s.info.screen_rect.bottom - s.info.screen_rect.top,
                    "isPrimary": s.info.is_primary,
                    "source": s.player.current_source(),
                    "paused": s.player.is_effectively_paused(),
                })
            })
            .collect();
        json!({
            "ok": true,
            "engine": "rust-mf-dx11",
            "memoryMb": (self.telemetry.memory_mb * 10.0).round() / 10.0,
            "privateMb": (self.telemetry.private_mb * 10.0).round() / 10.0,
            "cpuPercent": (self.telemetry.cpu_percent * 10.0).round() / 10.0,
            "onBattery": self.telemetry.on_battery,
            "userPaused": self.user_paused,
            "autoPaused": self.telemetry.auto_paused,
            "autoPauseReason": self.telemetry.auto_pause_reason,
            "monitors": mons,
            "config": self.cfg,
        })
    }

    fn refresh_status_cache(&self) {
        if let Ok(mut guard) = self.status_cache.lock() {
            *guard = self.build_status_json();
        }
    }

    fn update_tray_tooltip(&self) {
        if let Some(tray) = &self.tray {
            let state = if self.user_paused {
                "Paused (User)"
            } else if self.telemetry.auto_paused {
                &self.telemetry.auto_pause_reason
            } else if self.slots.iter().any(|s| !s.player.current_source().is_empty()) {
                "Playing"
            } else {
                "Idle"
            };
            let tip = format!(
                "WFS LiveWallpaper • {} ({:.1} MB)",
                state, self.telemetry.memory_mb
            );
            tray.update_tooltip(&tip);
        }
    }

    fn tick_watchdog(&mut self) {
        let monitors: Vec<MonitorInfo> = self.slots.iter().map(|s| s.info.clone()).collect();
        let (auto_paused, _reason, snap) = self
            .resource_monitor
            .evaluate_power_state(&self.cfg, &monitors);
        self.telemetry = snap;
        for slot in &mut self.slots {
            slot.player.set_auto_paused(auto_paused);
        }
        self.update_tray_tooltip();
        self.refresh_status_cache();

        if self.cfg.sync_lock_screen {
            if let Some(first_src) = self
                .slots
                .iter()
                .map(|s| s.player.current_source().to_string())
                .find(|s| !s.is_empty())
            {
                if first_src != self.last_lock_screen_source {
                    self.last_lock_screen_source = first_src.clone();
                    lock_screen::sync_lock_screen_in_background(first_src);
                }
            }
        }
    }

    fn process_ipc_queue(&mut self) {
        while let Ok(env) = self.ipc_rx.try_recv() {
            let resp = self.handle_ipc_command(&env.request);
            let _ = env.reply_tx.send(resp);
        }
    }

    fn handle_ipc_command(&mut self, req: &Value) -> Value {
        let cmd = req.get("cmd").and_then(|v| v.as_str()).unwrap_or("");
        match cmd {
            "ping" => json!({ "ok": true, "engine": "rust-mf-dx11" }),
            "status" => self.build_status_json(),
            "apply" => {
                let path = req.get("path").and_then(|v| v.as_str()).unwrap_or("");
                let monitor = req.get("monitor").and_then(|v| v.as_str()).unwrap_or("");
                if monitor.is_empty() || self.cfg.sync_monitors {
                    self.cfg.global_wallpaper_path = path.to_string();
                } else {
                    self.cfg
                        .monitor_wallpapers
                        .insert(monitor.to_string(), path.to_string());
                }
                self.cfg.save();
                self.apply_config_to_slots();
                json!({ "ok": true })
            }
            "pause" => {
                self.user_paused = true;
                self.apply_config_to_slots();
                json!({ "ok": true, "userPaused": true })
            }
            "resume" => {
                self.user_paused = false;
                self.apply_config_to_slots();
                json!({ "ok": true, "userPaused": false })
            }
            "toggle_pause" => {
                self.user_paused = !self.user_paused;
                self.apply_config_to_slots();
                json!({ "ok": true, "userPaused": self.user_paused })
            }
            "reload_config" => {
                let prev_auto = self.cfg.auto_start;
                self.cfg = AppConfig::load();
                if self.cfg.auto_start != prev_auto {
                    sync_auto_start_registry(self.cfg.auto_start);
                }
                self.apply_config_to_slots();
                json!({ "ok": true })
            }
            "update_settings" => {
                if let Some(cfg_val) = req.get("config") {
                    if let Ok(mut next) = serde_json::from_value::<AppConfig>(cfg_val.clone()) {
                        next.sanitize();
                        let auto_changed = next.auto_start != self.cfg.auto_start;
                        self.cfg = next;
                        self.cfg.save();
                        if auto_changed {
                            sync_auto_start_registry(self.cfg.auto_start);
                        }
                        self.apply_config_to_slots();
                        return json!({ "ok": true });
                    }
                }
                json!({ "ok": false, "error": "Invalid config payload" })
            }
            "quit" => {
                unsafe {
                    PostQuitMessage(0);
                }
                json!({ "ok": true })
            }
            _ => json!({ "ok": false, "error": format!("Unknown cmd: {cmd}") }),
        }
    }
}

fn launch_studio() {
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            let studio = dir.join("WfsStudio.exe");
            if studio.exists() {
                let mut wide: Vec<u16> = studio.to_string_lossy().encode_utf16().collect();
                wide.push(0);
                unsafe {
                    let _ = ShellExecuteW(
                        HWND::default(),
                        w!("open"),
                        PCWSTR(wide.as_ptr()),
                        PCWSTR::null(),
                        PCWSTR::null(),
                        windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL,
                    );
                }
            }
        }
    }
}

unsafe extern "system" fn wallpaper_wnd_proc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    DefWindowProcW(hwnd, msg, wparam, lparam)
}

unsafe extern "system" fn controller_wnd_proc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    let mut taskbar_msg = 0u32;
    ENGINE_STATE.with(|cell| {
        if let Some(rc) = cell.borrow().as_ref() {
            if let Ok(st) = rc.try_borrow() {
                taskbar_msg = st.taskbar_created_msg;
            }
        }
    });

    if taskbar_msg != 0 && msg == taskbar_msg {
        ENGINE_STATE.with(|cell| {
            if let Some(rc) = cell.borrow().as_ref() {
                if let Ok(mut st) = rc.try_borrow_mut() {
                    st.rebuild_monitors();
                    if let Some(tray) = &mut st.tray {
                        tray.add();
                    }
                }
            }
        });
        return LRESULT(0);
    }

    match msg {
        WM_TIMER if wparam.0 == TIMER_WATCHDOG_ID => {
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(mut st) = rc.try_borrow_mut() {
                        st.tick_watchdog();
                    }
                }
            });
            LRESULT(0)
        }
        WM_WFS_INIT_MONITORS => {
            log_engine_msg("[ok] WM_WFS_INIT_MONITORS start");
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(mut st) = rc.try_borrow_mut() {
                        st.rebuild_monitors();
                    }
                }
            });
            let _ = SetTimer(hwnd, TIMER_WATCHDOG_ID, 500, None);
            log_engine_msg("[ok] WM_WFS_INIT_MONITORS done");
            LRESULT(0)
        }
        WM_WFS_MEDIA_READY => {
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(st) = rc.try_borrow() {
                        if let Some(slot) = st.slots.get(wparam.0) {
                            slot.player.on_ready();
                        }
                    } else {
                        let _ = PostMessageW(hwnd, WM_WFS_MEDIA_READY, wparam, lparam);
                    }
                }
            });
            LRESULT(0)
        }
        WM_WFS_IPC_REQUEST => {
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(mut st) = rc.try_borrow_mut() {
                        st.process_ipc_queue();
                    } else {
                        let _ = PostMessageW(hwnd, WM_WFS_IPC_REQUEST, wparam, lparam);
                    }
                }
            });
            LRESULT(0)
        }
        WM_DISPLAYCHANGE => {
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(mut st) = rc.try_borrow_mut() {
                        st.rebuild_monitors();
                    }
                }
            });
            LRESULT(0)
        }
        WM_WTSSESSION_CHANGE => {
            let code = wparam.0 as u32;
            ENGINE_STATE.with(|cell| {
                if let Some(rc) = cell.borrow().as_ref() {
                    if let Ok(mut st) = rc.try_borrow_mut() {
                        if code == WTS_SESSION_LOCK {
                            st.resource_monitor.session_locked = true;
                        } else if code == WTS_SESSION_UNLOCK {
                            st.resource_monitor.session_locked = false;
                        }
                        st.tick_watchdog();
                    }
                }
            });
            LRESULT(0)
        }
        WM_WFS_TRAY => {
            let ev = (lparam.0 as u32) & 0xFFFF;
            if ev == WM_LBUTTONDBLCLK {
                launch_studio();
            } else if ev == WM_RBUTTONUP {
                ENGINE_STATE.with(|cell| {
                    if let Some(rc) = cell.borrow().as_ref() {
                        if let Ok(st) = rc.try_borrow() {
                            if let Some(tray) = &st.tray {
                                tray.show_menu(st.user_paused, st.cfg.muted);
                            }
                        }
                    }
                });
            }
            LRESULT(0)
        }
        WM_COMMAND => {
            let id = wparam.0 & 0xFFFF;
            match id {
                IDM_OPEN_STUDIO => launch_studio(),
                IDM_TOGGLE_PAUSE => {
                    ENGINE_STATE.with(|cell| {
                        if let Some(rc) = cell.borrow().as_ref() {
                            if let Ok(mut st) = rc.try_borrow_mut() {
                                st.user_paused = !st.user_paused;
                                st.apply_config_to_slots();
                            }
                        }
                    });
                }
                IDM_TOGGLE_MUTE => {
                    ENGINE_STATE.with(|cell| {
                        if let Some(rc) = cell.borrow().as_ref() {
                            if let Ok(mut st) = rc.try_borrow_mut() {
                                st.cfg.muted = !st.cfg.muted;
                                st.cfg.save();
                                st.apply_config_to_slots();
                            }
                        }
                    });
                }
                IDM_RELOAD => {
                    ENGINE_STATE.with(|cell| {
                        if let Some(rc) = cell.borrow().as_ref() {
                            if let Ok(mut st) = rc.try_borrow_mut() {
                                st.cfg = AppConfig::load();
                                st.rebuild_monitors();
                            }
                        }
                    });
                }
                IDM_QUIT => PostQuitMessage(0),
                _ => {}
            }
            LRESULT(0)
        }
        WM_DESTROY => {
            PostQuitMessage(0);
            LRESULT(0)
        }
        _ => DefWindowProcW(hwnd, msg, wparam, lparam),
    }
}

fn register_classes(hinst: windows::Win32::Foundation::HINSTANCE) {
    unsafe {
        let black_brush: HBRUSH = CreateSolidBrush(windows::Win32::Foundation::COLORREF(0));

        let (brand_icon, _) = crate::tray::load_brand_hicon(32);
        let wc_ctrl = WNDCLASSEXW {
            cbSize: std::mem::size_of::<WNDCLASSEXW>() as u32,
            lpfnWndProc: Some(controller_wnd_proc),
            hInstance: hinst,
            hIcon: brand_icon,
            hIconSm: brand_icon,
            lpszClassName: w!("WfsControllerWnd"),
            ..Default::default()
        };
        RegisterClassExW(&wc_ctrl);

        let wc_wall = WNDCLASSEXW {
            cbSize: std::mem::size_of::<WNDCLASSEXW>() as u32,
            style: CS_HREDRAW | CS_VREDRAW,
            lpfnWndProc: Some(wallpaper_wnd_proc),
            hInstance: hinst,
            hbrBackground: black_brush,
            lpszClassName: w!("WfsWallpaperWnd"),
            ..Default::default()
        };
        RegisterClassExW(&wc_wall);

        let wc_dim = WNDCLASSEXW {
            cbSize: std::mem::size_of::<WNDCLASSEXW>() as u32,
            lpfnWndProc: Some(wallpaper_wnd_proc),
            hInstance: hinst,
            hbrBackground: black_brush,
            lpszClassName: w!("WfsDimWnd"),
            ..Default::default()
        };
        RegisterClassExW(&wc_dim);
    }
}

fn log_engine_msg(msg: &str) {
    use std::io::Write;
    AppConfig::ensure_dirs();
    let log_path = AppConfig::base_data_dir().join("engine.log");
    if let Ok(mut f) = std::fs::OpenOptions::new()
        .create(true)
        .append(true)
        .open(log_path)
    {
        let _ = writeln!(f, "{msg}");
    }
}

fn reset_engine_log() {
    AppConfig::ensure_dirs();
    let log_path = AppConfig::base_data_dir().join("engine.log");
    let _ = std::fs::write(log_path, "[start] WFS-LiveWallpaper starting\n");
}

fn main() {
    reset_engine_log();
    std::panic::set_hook(Box::new(|info| {
        log_engine_msg(&format!("[panic] {info}"));
    }));
    unsafe {
        let mutex = CreateMutexW(None, false, w!("Local\\WfsLiveWallpaperEngineMutex"));
        if let Ok(m) = mutex {
            if GetLastError() == ERROR_ALREADY_EXISTS {
                log_engine_msg("[exit] Mutex already exists");
                let _ = CloseHandle(m);
                return;
            }
        }

        if let Err(e) = CoInitializeEx(None, COINIT_APARTMENTTHREADED).ok() {
            log_engine_msg(&format!("[fatal] CoInitializeEx failed: {e:?}"));
            return;
        }

        let hinst: windows::Win32::Foundation::HINSTANCE =
            GetModuleHandleW(None).unwrap_or_default().into();
        register_classes(hinst);

        let controller_hwnd = match CreateWindowExW(
            WS_EX_TOOLWINDOW,
            w!("WfsControllerWnd"),
            w!("WFS Controller"),
            WS_POPUP,
            0,
            0,
            0,
            0,
            None,
            None,
            hinst,
            None,
        ) {
            Ok(h) => h,
            Err(e) => {
                log_engine_msg(&format!("[fatal] CreateWindowExW controller failed: {e:?}"));
                CoUninitialize();
                return;
            }
        };

        let status_cache = Arc::new(Mutex::new(json!({
            "ok": true,
            "engine": "rust-mf-dx11",
            "memoryMb": 0.0,
            "privateMb": 0.0,
            "cpuPercent": 0.0,
            "onBattery": false,
            "userPaused": false,
            "autoPaused": false,
            "autoPauseReason": "",
            "monitors": [],
            "config": AppConfig::load()
        })));
        let (ipc_tx, ipc_rx) = mpsc::channel();
        start_ipc_server(controller_hwnd.0 as isize, ipc_tx, status_cache.clone());
        log_engine_msg("[ok] IPC server started");

        let shared_dx11 = match SharedDx11::init() {
            Ok(dx) => dx,
            Err(e) => {
                log_engine_msg(&format!("[fatal] SharedDx11::init failed: {e:?}"));
                let _ = DestroyWindow(controller_hwnd);
                CoUninitialize();
                return;
            }
        };
        log_engine_msg("[ok] SharedDx11 initialized");

        let _ = WTSRegisterSessionNotification(controller_hwnd, NOTIFY_FOR_THIS_SESSION);
        let taskbar_created_msg = RegisterWindowMessageW(w!("TaskbarCreated"));

        let cfg = AppConfig::load();
        let tray = TrayIcon::new(controller_hwnd);
        log_engine_msg("[ok] tray created");

        let state = Rc::new(RefCell::new(EngineState {
            cfg,
            shared_dx11,
            controller_hwnd,
            slots: Vec::new(),
            user_paused: false,
            last_lock_screen_source: String::new(),
            resource_monitor: ResourceMonitor::new(),
            telemetry: TelemetrySnapshot::default(),
            tray: Some(tray),
            ipc_rx,
            status_cache,
            taskbar_created_msg,
        }));

        ENGINE_STATE.with(|cell| {
            *cell.borrow_mut() = Some(state.clone());
        });

        let _ = PostMessageW(controller_hwnd, WM_WFS_INIT_MONITORS, WPARAM(0), LPARAM(0));
        log_engine_msg("[ok] entering message loop");

        let mut msg = MSG::default();
        while GetMessageW(&mut msg, None, 0, 0).as_bool() {
            let _ = TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }

        ENGINE_STATE.with(|cell| {
            *cell.borrow_mut() = None;
        });
        drop(state);

        let _ = WTSUnRegisterSessionNotification(controller_hwnd);
        let _ = DestroyWindow(controller_hwnd);
        let _ = MFShutdown();
        CoUninitialize();
    }
}
