use crate::config::AppConfig;
use crate::desktop_host::{get_class_name, MonitorInfo};
use std::ffi::c_void;
use windows::Win32::Foundation::{FILETIME, HWND, RECT};
use windows::Win32::Graphics::Dwm::{DwmGetWindowAttribute, DWMWA_CLOAKED};
use windows::Win32::System::Power::{GetSystemPowerStatus, SYSTEM_POWER_STATUS};
use windows::Win32::System::ProcessStatus::{
    GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS, PROCESS_MEMORY_COUNTERS_EX,
};
use windows::Win32::System::Threading::{GetCurrentProcess, GetProcessTimes};
use windows::Win32::UI::WindowsAndMessaging::{
    GetForegroundWindow, GetWindowRect, IsIconic, IsWindowVisible, IsZoomed,
};

#[derive(Debug, Clone, Default)]
pub struct TelemetrySnapshot {
    pub memory_mb: f64,
    pub private_mb: f64,
    pub cpu_percent: f64,
    pub on_battery: bool,
    pub auto_paused: bool,
    pub auto_pause_reason: String,
}

pub struct ResourceMonitor {
    last_wall_100ns: u64,
    last_proc_100ns: u64,
    cpu_count: f64,
    pub session_locked: bool,
}

impl ResourceMonitor {
    pub fn new() -> Self {
        let cpu_count = std::thread::available_parallelism()
            .map(|n| n.get() as f64)
            .unwrap_or(4.0);
        let (wall, proc_t) = sample_times();
        Self {
            last_wall_100ns: wall,
            last_proc_100ns: proc_t,
            cpu_count,
            session_locked: false,
        }
    }

    pub fn evaluate_power_state(
        &mut self,
        cfg: &AppConfig,
        monitors: &[MonitorInfo],
    ) -> (bool, String, TelemetrySnapshot) {
        let on_battery = is_on_battery();
        let mut reason = String::new();

        if cfg.pause_on_lock && self.session_locked {
            reason = "Session locked".to_string();
        } else if cfg.pause_on_battery && on_battery {
            reason = "On battery power".to_string();
        } else if cfg.pause_on_fullscreen || cfg.pause_on_maximized {
            if let Some(fg) = active_foreground_window() {
                if cfg.pause_on_fullscreen && is_fullscreen_window(fg, monitors) {
                    reason = "Fullscreen app active".to_string();
                } else if cfg.pause_on_maximized && unsafe { IsZoomed(fg).as_bool() } {
                    reason = "Maximized window active".to_string();
                }
            }
        }

        let paused = !reason.is_empty();
        let (ws_mb, priv_mb) = get_memory_stats_mb();
        let snap = TelemetrySnapshot {
            memory_mb: ws_mb,
            private_mb: priv_mb,
            cpu_percent: self.sample_cpu_percent(),
            on_battery,
            auto_paused: paused,
            auto_pause_reason: reason.clone(),
        };
        (paused, reason, snap)
    }

    fn sample_cpu_percent(&mut self) -> f64 {
        let (wall, proc_t) = sample_times();
        let d_wall = wall.saturating_sub(self.last_wall_100ns);
        let d_proc = proc_t.saturating_sub(self.last_proc_100ns);
        self.last_wall_100ns = wall;
        self.last_proc_100ns = proc_t;
        if d_wall == 0 {
            return 0.0;
        }
        ((d_proc as f64 / d_wall as f64) / self.cpu_count * 100.0).clamp(0.0, 100.0)
    }
}

pub fn is_on_battery() -> bool {
    let mut sps = SYSTEM_POWER_STATUS::default();
    if unsafe { GetSystemPowerStatus(&mut sps).is_ok() } {
        return sps.ACLineStatus == 0;
    }
    false
}

pub fn get_memory_stats_mb() -> (f64, f64) {
    let mut pmc = PROCESS_MEMORY_COUNTERS_EX {
        cb: std::mem::size_of::<PROCESS_MEMORY_COUNTERS_EX>() as u32,
        ..Default::default()
    };
    unsafe {
        let ptr = (&mut pmc as *mut PROCESS_MEMORY_COUNTERS_EX).cast::<PROCESS_MEMORY_COUNTERS>();
        if GetProcessMemoryInfo(GetCurrentProcess(), ptr, pmc.cb).is_ok() {
            let ws = pmc.WorkingSetSize as f64 / (1024.0 * 1024.0);
            let priv_mem = pmc.PrivateUsage as f64 / (1024.0 * 1024.0);
            return (ws, priv_mem);
        }
    }
    (0.0, 0.0)
}

fn active_foreground_window() -> Option<HWND> {
    unsafe {
        let fg = GetForegroundWindow();
        if fg.0.is_null() || !IsWindowVisible(fg).as_bool() || IsIconic(fg).as_bool() {
            return None;
        }
        let cls = get_class_name(fg);
        if matches!(
            cls.as_str(),
            "Progman"
                | "WorkerW"
                | "Shell_TrayWnd"
                | "Shell_SecondaryTrayWnd"
                | "Windows.UI.Core.CoreWindow"
                | "XamlExplorerHostWindow"
        ) {
            return None;
        }
        let mut cloaked: u32 = 0;
        let _ = DwmGetWindowAttribute(
            fg,
            DWMWA_CLOAKED,
            &mut cloaked as *mut u32 as *mut c_void,
            std::mem::size_of::<u32>() as u32,
        );
        if cloaked != 0 {
            return None;
        }
        Some(fg)
    }
}

fn is_fullscreen_window(hwnd: HWND, monitors: &[MonitorInfo]) -> bool {
    let mut rc = RECT::default();
    if unsafe { GetWindowRect(hwnd, &mut rc).is_err() } {
        return false;
    }
    for m in monitors {
        let mr = m.screen_rect;
        let tol = 2;
        if rc.left <= mr.left + tol
            && rc.top <= mr.top + tol
            && rc.right >= mr.right - tol
            && rc.bottom >= mr.bottom - tol
        {
            return true;
        }
    }
    false
}

fn filetime_to_u64(ft: FILETIME) -> u64 {
    ((ft.dwHighDateTime as u64) << 32) | (ft.dwLowDateTime as u64)
}

fn sample_times() -> (u64, u64) {
    let mut create = FILETIME::default();
    let mut exit = FILETIME::default();
    let mut kernel = FILETIME::default();
    let mut user = FILETIME::default();
    let ok = unsafe {
        GetProcessTimes(
            GetCurrentProcess(),
            &mut create,
            &mut exit,
            &mut kernel,
            &mut user,
        )
        .is_ok()
    };
    let wall = std::time::SystemTime::now()
        .duration_since(std::time::UNIX_EPOCH)
        .map(|d| (d.as_nanos() / 100) as u64)
        .unwrap_or(0);
    if !ok {
        return (wall, 0);
    }
    (wall, filetime_to_u64(kernel) + filetime_to_u64(user))
}
