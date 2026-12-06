use windows::core::{w, PCWSTR};
use windows::Win32::Foundation::{HWND, LPARAM, POINT, WPARAM};
use windows::Win32::UI::Shell::{
    Shell_NotifyIconW, NIF_ICON, NIF_MESSAGE, NIF_TIP, NIM_ADD, NIM_DELETE, NIM_MODIFY,
    NOTIFYICONDATAW,
};
use windows::Win32::UI::WindowsAndMessaging::{
    AppendMenuW, CreateIconFromResourceEx, CreatePopupMenu, DestroyIcon, DestroyMenu, GetCursorPos,
    LoadIconW, PostMessageW, SetForegroundWindow, TrackPopupMenu, HICON, IDI_APPLICATION,
    LR_DEFAULTCOLOR, MF_CHECKED, MF_SEPARATOR, MF_STRING, MF_UNCHECKED, TPM_BOTTOMALIGN,
    TPM_LEFTALIGN, WM_APP, WM_COMMAND,
};

const BRAND_ICON_PNG: &[u8] = include_bytes!("../docs/assets/wfs-icon.png");

/// Loads the embedded WFS brand squircle icon at `size`x`size`, falling back to `IDI_APPLICATION`.
pub fn load_brand_hicon(size: i32) -> (HICON, bool) {
    unsafe {
        if let Ok(hicon) = CreateIconFromResourceEx(
            BRAND_ICON_PNG,
            true,
            0x0003_0000,
            size,
            size,
            LR_DEFAULTCOLOR,
        ) {
            if !hicon.0.is_null() {
                return (hicon, true);
            }
        }
        (
            LoadIconW(None, IDI_APPLICATION).unwrap_or_default(),
            false,
        )
    }
}

pub const WM_WFS_TRAY: u32 = WM_APP + 30;
pub const IDM_OPEN_STUDIO: usize = 1001;
pub const IDM_TOGGLE_PAUSE: usize = 1002;
pub const IDM_TOGGLE_MUTE: usize = 1003;
pub const IDM_RELOAD: usize = 1004;
pub const IDM_QUIT: usize = 1005;

pub struct TrayIcon {
    hwnd: HWND,
    hicon: HICON,
    owns_icon: bool,
    added: bool,
}

impl TrayIcon {
    pub fn new(hwnd: HWND) -> Self {
        let (hicon, owns_icon) = load_brand_hicon(32);
        let mut tray = Self {
            hwnd,
            hicon,
            owns_icon,
            added: false,
        };
        tray.add();
        tray
    }

    fn build_data(&self, tip: &str) -> NOTIFYICONDATAW {
        let mut nid = NOTIFYICONDATAW {
            cbSize: std::mem::size_of::<NOTIFYICONDATAW>() as u32,
            hWnd: self.hwnd,
            uID: 1,
            uFlags: NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage: WM_WFS_TRAY,
            hIcon: self.hicon,
            ..Default::default()
        };
        let utf16: Vec<u16> = tip.encode_utf16().take(127).collect();
        for (i, &c) in utf16.iter().enumerate() {
            nid.szTip[i] = c;
        }
        nid
    }

    pub fn add(&mut self) {
        let nid = self.build_data("WFS LiveWallpaper • Background Engine");
        unsafe {
            self.added = Shell_NotifyIconW(NIM_ADD, &nid).as_bool();
        }
    }

    pub fn update_tooltip(&self, tip: &str) {
        if !self.added {
            return;
        }
        let mut nid = self.build_data(tip);
        nid.uFlags = NIF_TIP;
        unsafe {
            let _ = Shell_NotifyIconW(NIM_MODIFY, &nid);
        }
    }

    pub fn show_menu(&self, user_paused: bool, muted: bool) {
        unsafe {
            let Ok(menu) = CreatePopupMenu() else {
                return;
            };
            let _ = AppendMenuW(menu, MF_STRING, IDM_OPEN_STUDIO, w!("Open WFS Studio"));
            let _ = AppendMenuW(menu, MF_SEPARATOR, 0, PCWSTR::null());

            let pause_flags = if user_paused {
                MF_STRING | MF_CHECKED
            } else {
                MF_STRING | MF_UNCHECKED
            };
            let pause_label = if user_paused {
                w!("Resume Wallpaper")
            } else {
                w!("Pause Wallpaper")
            };
            let _ = AppendMenuW(menu, pause_flags, IDM_TOGGLE_PAUSE, pause_label);

            let mute_flags = if muted {
                MF_STRING | MF_CHECKED
            } else {
                MF_STRING | MF_UNCHECKED
            };
            let _ = AppendMenuW(menu, mute_flags, IDM_TOGGLE_MUTE, w!("Mute Audio"));
            let _ = AppendMenuW(menu, MF_STRING, IDM_RELOAD, w!("Reload Monitors & Config"));
            let _ = AppendMenuW(menu, MF_SEPARATOR, 0, PCWSTR::null());
            let _ = AppendMenuW(menu, MF_STRING, IDM_QUIT, w!("Quit WFS Engine"));

            let mut pt = POINT::default();
            let _ = GetCursorPos(&mut pt);
            let _ = SetForegroundWindow(self.hwnd);
            let cmd = TrackPopupMenu(
                menu,
                TPM_LEFTALIGN | TPM_BOTTOMALIGN | windows::Win32::UI::WindowsAndMessaging::TPM_RETURNCMD,
                pt.x,
                pt.y,
                0,
                self.hwnd,
                None,
            );
            let _ = DestroyMenu(menu);
            if cmd.0 != 0 {
                let _ = PostMessageW(self.hwnd, WM_COMMAND, WPARAM(cmd.0 as usize), LPARAM(0));
            }
        }
    }
}

impl Drop for TrayIcon {
    fn drop(&mut self) {
        if self.added {
            let nid = self.build_data("");
            unsafe {
                let _ = Shell_NotifyIconW(NIM_DELETE, &nid);
            }
        }
        if self.owns_icon && !self.hicon.0.is_null() {
            unsafe {
                let _ = DestroyIcon(self.hicon);
            }
        }
    }
}
