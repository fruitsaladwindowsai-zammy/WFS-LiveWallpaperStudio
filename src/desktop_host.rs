use std::ffi::c_void;
use windows::core::{w, PCWSTR};
use windows::Win32::Foundation::{BOOL, HWND, LPARAM, POINT, RECT};
use windows::Win32::Graphics::Gdi::{
    EnumDisplayMonitors, GetMonitorInfoW, MapWindowPoints, HDC, HMONITOR, MONITORINFOEXW,
};
use windows::Win32::UI::WindowsAndMessaging::{
    EnumWindows, FindWindowExW, FindWindowW, GetClassNameW, GetWindowRect, IsWindow,
    IsWindowVisible, SendMessageTimeoutW, SetParent, SetWindowPos, HWND_BOTTOM, HWND_TOP,
    SMTO_NORMAL, SWP_NOACTIVATE, SWP_NOMOVE, SWP_NOSIZE, SWP_SHOWWINDOW,
};

#[derive(Debug, Clone)]
pub struct MonitorInfo {
    pub device_name: String,
    pub screen_rect: RECT,
    pub is_primary: bool,
}

#[derive(Debug, Clone, Copy)]
pub struct DesktopTarget {
    pub parent_hwnd: HWND,
    pub def_view_hwnd: HWND,
    pub is_raised_progman: bool,
}

pub fn get_class_name(hwnd: HWND) -> String {
    let mut buf = [0u16; 256];
    let len = unsafe { GetClassNameW(hwnd, &mut buf) };
    if len <= 0 {
        return String::new();
    }
    String::from_utf16_lossy(&buf[..len as usize])
}

/// Locates the desktop wallpaper host window behind desktop icons (`SHELLDLL_DefView`).
/// Supports both classic Windows 10/11 top-level `WorkerW` and Windows 11 24H2+ raised `Progman`.
pub fn find_desktop_target() -> Option<DesktopTarget> {
    unsafe {
        let progman = FindWindowW(w!("Progman"), PCWSTR::null()).ok()?;
        if progman.0.is_null() {
            return None;
        }

        // Trigger Windows shell to ensure the wallpaper WorkerW layer exists.
        let mut result: usize = 0;
        let _ = SendMessageTimeoutW(
            progman,
            0x052C,
            windows::Win32::Foundation::WPARAM(0xD),
            LPARAM(0x1),
            SMTO_NORMAL,
            1000,
            Some(&mut result),
        );

        // Fallback trigger used on older shell builds.
        let _ = SendMessageTimeoutW(
            progman,
            0x052C,
            windows::Win32::Foundation::WPARAM(0),
            LPARAM(0),
            SMTO_NORMAL,
            500,
            Some(&mut result),
        );

        // 1) Check Windows 11 24H2+ raised desktop structure:
        //    SHELLDLL_DefView and WorkerW live directly inside Progman.
        if let Ok(def_view_in_progman) =
            FindWindowExW(progman, HWND::default(), w!("SHELLDLL_DefView"), PCWSTR::null())
        {
            if !def_view_in_progman.0.is_null() {
                if let Ok(child_worker) =
                    FindWindowExW(progman, HWND::default(), w!("WorkerW"), PCWSTR::null())
                {
                    if !child_worker.0.is_null() && IsWindow(child_worker).as_bool() {
                        return Some(DesktopTarget {
                            parent_hwnd: child_worker,
                            def_view_hwnd: def_view_in_progman,
                            is_raised_progman: true,
                        });
                    }
                }
                // Direct Progman child positioned behind SHELLDLL_DefView
                return Some(DesktopTarget {
                    parent_hwnd: progman,
                    def_view_hwnd: def_view_in_progman,
                    is_raised_progman: true,
                });
            }
        }

        // 2) Classic Windows 10 / pre-24H2 structure:
        //    Top-level WorkerW holds SHELLDLL_DefView, and the next WorkerW is the wallpaper host.
        struct SearchState {
            workerw: HWND,
            def_view: HWND,
        }
        let mut state = SearchState {
            workerw: HWND::default(),
            def_view: HWND::default(),
        };

        unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
            let st = &mut *(lparam.0 as *mut SearchState);
            if let Ok(def_view) =
                FindWindowExW(hwnd, HWND::default(), w!("SHELLDLL_DefView"), PCWSTR::null())
            {
                if !def_view.0.is_null() {
                    st.def_view = def_view;
                    if let Ok(next_worker) =
                        FindWindowExW(HWND::default(), hwnd, w!("WorkerW"), PCWSTR::null())
                    {
                        if !next_worker.0.is_null() {
                            st.workerw = next_worker;
                            return BOOL(0);
                        }
                    }
                }
            }
            BOOL(1)
        }

        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut state as *mut _ as isize));
        if !state.workerw.0.is_null() && IsWindow(state.workerw).as_bool() {
            return Some(DesktopTarget {
                parent_hwnd: state.workerw,
                def_view_hwnd: state.def_view,
                is_raised_progman: false,
            });
        }

        Some(DesktopTarget {
            parent_hwnd: progman,
            def_view_hwnd: HWND::default(),
            is_raised_progman: false,
        })
    }
}

/// Parents `child` to `target.parent_hwnd` and positions it cleanly behind desktop icons.
pub fn attach_to_desktop(child: HWND, target: DesktopTarget, screen_rect: RECT) {
    unsafe {
        let _ = SetParent(child, target.parent_hwnd);

        let mut pts = [
            POINT {
                x: screen_rect.left,
                y: screen_rect.top,
            },
            POINT {
                x: screen_rect.right,
                y: screen_rect.bottom,
            },
        ];
        let _ = MapWindowPoints(HWND::default(), target.parent_hwnd, &mut pts);

        let w = (pts[1].x - pts[0].x).max(1);
        let h = (pts[1].y - pts[0].y).max(1);

        let insert_after = if target.is_raised_progman
            && target.parent_hwnd != HWND::default()
            && get_class_name(target.parent_hwnd) == "Progman"
            && !target.def_view_hwnd.0.is_null()
        {
            target.def_view_hwnd
        } else {
            HWND_TOP
        };

        let _ = SetWindowPos(
            child,
            insert_after,
            pts[0].x,
            pts[0].y,
            w,
            h,
            SWP_NOACTIVATE | SWP_SHOWWINDOW,
        );

        // Ensure raised child WorkerW stays below SHELLDLL_DefView
        if target.is_raised_progman
            && get_class_name(target.parent_hwnd) == "WorkerW"
            && !target.def_view_hwnd.0.is_null()
        {
            let _ = SetWindowPos(
                target.parent_hwnd,
                target.def_view_hwnd,
                0,
                0,
                0,
                0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE,
            );
        }
    }
}

pub fn place_below_in_parent(child: HWND, sibling_above: HWND) {
    unsafe {
        let after = if sibling_above.0.is_null() {
            HWND_BOTTOM
        } else {
            sibling_above
        };
        let _ = SetWindowPos(
            child,
            after,
            0,
            0,
            0,
            0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE,
        );
    }
}

pub fn enumerate_monitors() -> Vec<MonitorInfo> {
    let mut list: Vec<MonitorInfo> = Vec::new();
    unsafe extern "system" fn mon_proc(
        hmon: HMONITOR,
        _hdc: HDC,
        _lprc: *mut RECT,
        lparam: LPARAM,
    ) -> BOOL {
        let out = &mut *(lparam.0 as *mut Vec<MonitorInfo>);
        let mut mi = MONITORINFOEXW::default();
        mi.monitorInfo.cbSize = std::mem::size_of::<MONITORINFOEXW>() as u32;
        if GetMonitorInfoW(hmon, &mut mi.monitorInfo).as_bool() {
            let end = mi
                .szDevice
                .iter()
                .position(|&c| c == 0)
                .unwrap_or(mi.szDevice.len());
            let name = String::from_utf16_lossy(&mi.szDevice[..end]);
            let is_primary = (mi.monitorInfo.dwFlags & 1) != 0;
            out.push(MonitorInfo {
                device_name: name,
                screen_rect: mi.monitorInfo.rcMonitor,
                is_primary,
            });
        }
        BOOL(1)
    }

    unsafe {
        let _ = EnumDisplayMonitors(
            HDC::default(),
            None,
            Some(mon_proc),
            LPARAM(&mut list as *mut _ as isize),
        );
    }
    list.sort_by_key(|m| (!m.is_primary, m.screen_rect.left, m.screen_rect.top));
    list
}

#[allow(dead_code)]
pub fn is_window_covering_rect(hwnd: HWND, target: RECT) -> bool {
    if hwnd.0.is_null() || unsafe { !IsWindowVisible(hwnd).as_bool() } {
        return false;
    }
    let mut rc = RECT::default();
    if unsafe { GetWindowRect(hwnd, &mut rc).is_err() } {
        return false;
    }
    rc.left <= target.left
        && rc.top <= target.top
        && rc.right >= target.right
        && rc.bottom >= target.bottom
}

#[allow(dead_code)]
fn _unused_void_ptr(_p: *const c_void) {}
