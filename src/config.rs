use serde::{Deserialize, Serialize};
use std::collections::HashMap;
use std::fs;
use std::path::PathBuf;
use windows::core::PCWSTR;
use windows::Win32::System::Registry::{
    RegCloseKey, RegDeleteValueW, RegOpenKeyExW, RegSetValueExW, HKEY, HKEY_CURRENT_USER,
    KEY_WRITE, REG_SZ,
};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum VideoFitMode {
    Fill,
    Fit,
    Stretch,
}

impl VideoFitMode {
    pub fn parse(value: &str) -> Self {
        if value.eq_ignore_ascii_case("Fit") {
            Self::Fit
        } else if value.eq_ignore_ascii_case("Stretch") {
            Self::Stretch
        } else {
            Self::Fill
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppConfig {
    #[serde(default = "default_true")]
    pub sync_monitors: bool,
    #[serde(default)]
    pub global_wallpaper_path: String,
    #[serde(default)]
    pub monitor_wallpapers: HashMap<String, String>,
    #[serde(default = "default_fit")]
    pub fit_mode: String,
    #[serde(default = "default_rate")]
    pub playback_rate: f64,
    #[serde(default)]
    pub volume: f64,
    #[serde(default = "default_true")]
    pub muted: bool,
    #[serde(default)]
    pub dim_percent: i32,
    #[serde(default = "default_true")]
    pub pause_on_fullscreen: bool,
    #[serde(default)]
    pub pause_on_maximized: bool,
    #[serde(default = "default_true")]
    pub pause_on_battery: bool,
    #[serde(default = "default_true")]
    pub pause_on_lock: bool,
    #[serde(default = "default_true")]
    pub sync_lock_screen: bool,
    #[serde(default)]
    pub auto_start: bool,
    #[serde(default)]
    pub pexels_api_key: String,
    #[serde(default)]
    pub pixabay_api_key: String,
}

fn default_true() -> bool {
    true
}

fn default_fit() -> String {
    "Fill".to_string()
}

fn default_rate() -> f64 {
    1.0
}

impl Default for AppConfig {
    fn default() -> Self {
        Self {
            sync_monitors: true,
            global_wallpaper_path: String::new(),
            monitor_wallpapers: HashMap::new(),
            fit_mode: default_fit(),
            playback_rate: 1.0,
            volume: 0.0,
            muted: true,
            dim_percent: 0,
            pause_on_fullscreen: true,
            pause_on_maximized: false,
            pause_on_battery: true,
            pause_on_lock: true,
            sync_lock_screen: true,
            auto_start: false,
            pexels_api_key: String::new(),
            pixabay_api_key: String::new(),
        }
    }
}

impl AppConfig {
    pub fn base_data_dir() -> PathBuf {
        if let Ok(custom) = std::env::var("WFS_DATA_DIR") {
            if !custom.is_empty() {
                return PathBuf::from(custom);
            }
        }
        let local = std::env::var("LOCALAPPDATA").unwrap_or_else(|_| ".".to_string());
        PathBuf::from(local).join("WFS-LiveWallpaper")
    }

    pub fn wallpapers_dir() -> PathBuf {
        Self::base_data_dir().join("Wallpapers")
    }

    pub fn config_path() -> PathBuf {
        Self::base_data_dir().join("config.json")
    }

    pub fn ensure_dirs() {
        let _ = fs::create_dir_all(Self::base_data_dir());
        let _ = fs::create_dir_all(Self::wallpapers_dir());
    }

    pub fn load() -> Self {
        Self::ensure_dirs();
        let path = Self::config_path();
        if let Ok(raw) = fs::read_to_string(&path) {
            if let Ok(mut cfg) = serde_json::from_str::<AppConfig>(&raw) {
                cfg.sanitize();
                return cfg;
            }
        }
        Self::default()
    }

    pub fn save(&self) {
        Self::ensure_dirs();
        if let Ok(json) = serde_json::to_string_pretty(self) {
            let _ = fs::write(Self::config_path(), json);
        }
    }

    pub fn sanitize(&mut self) {
        self.playback_rate = self.playback_rate.clamp(0.25, 2.0);
        self.volume = self.volume.clamp(0.0, 1.0);
        self.dim_percent = self.dim_percent.clamp(0, 80);
    }

    pub fn wallpaper_for_monitor(&self, device_name: &str) -> Option<String> {
        if self.sync_monitors {
            if self.global_wallpaper_path.is_empty() {
                None
            } else {
                Some(self.global_wallpaper_path.clone())
            }
        } else {
            self.monitor_wallpapers
                .get(device_name)
                .filter(|p| !p.is_empty())
                .cloned()
                .or_else(|| {
                    if self.global_wallpaper_path.is_empty() {
                        None
                    } else {
                        Some(self.global_wallpaper_path.clone())
                    }
                })
        }
    }
}

pub fn sync_auto_start_registry(enabled: bool) {
    let subkey: Vec<u16> = "Software\\Microsoft\\Windows\\CurrentVersion\\Run\0"
        .encode_utf16()
        .collect();
    let value_name: Vec<u16> = "WfsLiveWallpaper\0".encode_utf16().collect();

    unsafe {
        let mut hkey = HKEY::default();
        if RegOpenKeyExW(
            HKEY_CURRENT_USER,
            PCWSTR(subkey.as_ptr()),
            0,
            KEY_WRITE,
            &mut hkey,
        )
        .is_err()
        {
            return;
        }

        if enabled {
            if let Ok(exe_path) = std::env::current_exe() {
                let cmd = format!("\"{}\"", exe_path.display());
                let mut wide: Vec<u16> = cmd.encode_utf16().collect();
                wide.push(0);
                let byte_len = wide.len() * 2;
                let bytes = std::slice::from_raw_parts(wide.as_ptr() as *const u8, byte_len);
                let _ = RegSetValueExW(hkey, PCWSTR(value_name.as_ptr()), 0, REG_SZ, Some(bytes));
            }
        } else {
            let _ = RegDeleteValueW(hkey, PCWSTR(value_name.as_ptr()));
        }

        let _ = RegCloseKey(hkey);
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn fit_mode_parsing() {
        assert_eq!(VideoFitMode::parse("Fill"), VideoFitMode::Fill);
        assert_eq!(VideoFitMode::parse("fit"), VideoFitMode::Fit);
        assert_eq!(VideoFitMode::parse("STRETCH"), VideoFitMode::Stretch);
        assert_eq!(VideoFitMode::parse("unknown"), VideoFitMode::Fill);
    }

    #[test]
    fn config_sanitize_clamps_bounds() {
        let mut cfg = AppConfig {
            playback_rate: 9.0,
            volume: -2.0,
            dim_percent: 120,
            ..Default::default()
        };
        cfg.sanitize();
        assert!((cfg.playback_rate - 2.0).abs() < f64::EPSILON);
        assert!((cfg.volume - 0.0).abs() < f64::EPSILON);
        assert_eq!(cfg.dim_percent, 80);
    }

    #[test]
    fn monitor_wallpaper_resolution() {
        let mut cfg = AppConfig {
            sync_monitors: false,
            global_wallpaper_path: "global.mp4".to_string(),
            ..Default::default()
        };
        cfg.monitor_wallpapers
            .insert("\\\\.\\DISPLAY2".to_string(), "second.mp4".to_string());

        assert_eq!(
            cfg.wallpaper_for_monitor("\\\\.\\DISPLAY2").as_deref(),
            Some("second.mp4")
        );
        assert_eq!(
            cfg.wallpaper_for_monitor("\\\\.\\DISPLAY1").as_deref(),
            Some("global.mp4")
        );

        cfg.sync_monitors = true;
        assert_eq!(
            cfg.wallpaper_for_monitor("\\\\.\\DISPLAY2").as_deref(),
            Some("global.mp4")
        );
    }
}
