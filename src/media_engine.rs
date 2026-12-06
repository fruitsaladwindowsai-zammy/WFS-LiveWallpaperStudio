use crate::config::VideoFitMode;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use windows::core::{implement, Interface, Result, BSTR};
use windows::Win32::Foundation::{HWND, LPARAM, RECT, WPARAM};
use windows::Win32::Graphics::Direct3D::{
    D3D_DRIVER_TYPE_HARDWARE, D3D_FEATURE_LEVEL_10_0, D3D_FEATURE_LEVEL_10_1,
    D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_11_1,
};
use windows::Win32::Graphics::Direct3D10::ID3D10Multithread;
use windows::Win32::Graphics::Direct3D11::{
    D3D11CreateDevice, ID3D11Device, D3D11_CREATE_DEVICE_BGRA_SUPPORT, D3D11_SDK_VERSION,
};
use windows::Win32::Graphics::Dxgi::Common::DXGI_FORMAT_B8G8R8A8_UNORM;
use windows::Win32::Media::MediaFoundation::{
    CLSID_MFMediaEngineClassFactory, IMFMediaEngineClassFactory, IMFMediaEngineEx,
    IMFMediaEngineNotify, IMFMediaEngineNotify_Impl, MFCreateAttributes, MFCreateDXGIDeviceManager,
    MFStartup, MFVideoNormalizedRect, MFARGB, MFSTARTUP_FULL, MF_MEDIA_ENGINE_CALLBACK,
    MF_MEDIA_ENGINE_DXGI_MANAGER, MF_MEDIA_ENGINE_EVENT_CANPLAY,
    MF_MEDIA_ENGINE_EVENT_LOADEDMETADATA, MF_MEDIA_ENGINE_PLAYBACK_HWND,
    MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT, MF_VERSION,
};
use windows::Win32::System::Com::{CoCreateInstance, CLSCTX_INPROC_SERVER};
use windows::Win32::UI::WindowsAndMessaging::{GetClientRect, PostMessageW, WM_APP};

pub const WM_WFS_MEDIA_READY: u32 = WM_APP + 10;

pub struct SharedDx11 {
    pub _d3d_device: ID3D11Device,
    pub dxgi_manager: windows::Win32::Media::MediaFoundation::IMFDXGIDeviceManager,
}

impl SharedDx11 {
    pub fn init() -> Result<Self> {
        unsafe {
            MFStartup(MF_VERSION, MFSTARTUP_FULL)?;

            let levels = [
                D3D_FEATURE_LEVEL_11_1,
                D3D_FEATURE_LEVEL_11_0,
                D3D_FEATURE_LEVEL_10_1,
                D3D_FEATURE_LEVEL_10_0,
            ];
            let mut device: Option<ID3D11Device> = None;
            D3D11CreateDevice(
                None,
                D3D_DRIVER_TYPE_HARDWARE,
                None,
                D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                Some(&levels),
                D3D11_SDK_VERSION,
                Some(&mut device),
                None,
                None,
            )?;

            let d3d_device = device.ok_or_else(windows::core::Error::from_win32)?;
            if let Ok(mt) = d3d_device.cast::<ID3D10Multithread>() {
                let _ = mt.SetMultithreadProtected(true);
            }

            let mut reset_token = 0u32;
            let mut dxgi_manager = None;
            MFCreateDXGIDeviceManager(&mut reset_token, &mut dxgi_manager)?;
            let dxgi_manager = dxgi_manager.ok_or_else(windows::core::Error::from_win32)?;
            dxgi_manager.ResetDevice(&d3d_device, reset_token)?;

            Ok(Self {
                _d3d_device: d3d_device,
                dxgi_manager,
            })
        }
    }
}

#[implement(IMFMediaEngineNotify)]
struct MediaNotify {
    notify_hwnd: isize,
    monitor_index: usize,
    ready: Arc<AtomicBool>,
}

#[allow(non_snake_case)]
impl IMFMediaEngineNotify_Impl for MediaNotify_Impl {
    fn EventNotify(&self, event: u32, _param1: usize, _param2: u32) -> Result<()> {
        if event == MF_MEDIA_ENGINE_EVENT_LOADEDMETADATA.0 as u32
            || event == MF_MEDIA_ENGINE_EVENT_CANPLAY.0 as u32
        {
            self.ready.store(true, Ordering::Relaxed);
            if self.notify_hwnd != 0 {
                unsafe {
                    let _ = PostMessageW(
                        HWND(self.notify_hwnd as *mut _),
                        WM_WFS_MEDIA_READY,
                        WPARAM(self.monitor_index),
                        LPARAM(0),
                    );
                }
            }
        }
        Ok(())
    }
}

pub struct MediaPlayer {
    engine: IMFMediaEngineEx,
    target_hwnd: HWND,
    ready: Arc<AtomicBool>,
    current_source: String,
    fit_mode: VideoFitMode,
    user_paused: bool,
    auto_paused: bool,
}

impl MediaPlayer {
    pub fn new(
        shared: &SharedDx11,
        target_hwnd: HWND,
        notify_hwnd: HWND,
        monitor_index: usize,
    ) -> Result<Self> {
        unsafe {
            let ready = Arc::new(AtomicBool::new(false));
            let notify: IMFMediaEngineNotify = MediaNotify {
                notify_hwnd: notify_hwnd.0 as isize,
                monitor_index,
                ready: ready.clone(),
            }
            .into();

            let mut attrs = None;
            MFCreateAttributes(&mut attrs, 4)?;
            let attrs = attrs.ok_or_else(windows::core::Error::from_win32)?;

            attrs.SetUnknown(&MF_MEDIA_ENGINE_CALLBACK, &notify)?;
            attrs.SetUnknown(&MF_MEDIA_ENGINE_DXGI_MANAGER, &shared.dxgi_manager)?;
            attrs.SetUINT64(&MF_MEDIA_ENGINE_PLAYBACK_HWND, target_hwnd.0 as usize as u64)?;
            attrs.SetUINT32(
                &MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT,
                DXGI_FORMAT_B8G8R8A8_UNORM.0 as u32,
            )?;

            let factory: IMFMediaEngineClassFactory =
                CoCreateInstance(&CLSID_MFMediaEngineClassFactory, None, CLSCTX_INPROC_SERVER)?;
            let base = factory.CreateInstance(0, &attrs)?;
            let engine: IMFMediaEngineEx = base.cast()?;

            let _ = engine.SetLoop(true);
            let _ = engine.SetAutoPlay(true);
            let _ = engine.SetMuted(true);

            Ok(Self {
                engine,
                target_hwnd,
                ready,
                current_source: String::new(),
                fit_mode: VideoFitMode::Fill,
                user_paused: false,
                auto_paused: false,
            })
        }
    }

    pub fn set_source(&mut self, path_or_url: &str) -> Result<()> {
        if self.current_source == path_or_url && !path_or_url.is_empty() {
            return Ok(());
        }
        self.current_source = path_or_url.to_string();
        self.ready.store(false, Ordering::Relaxed);
        if path_or_url.is_empty() {
            unsafe {
                let _ = self.engine.Pause();
            }
            return Ok(());
        }

        let bstr = BSTR::from(path_or_url);
        unsafe {
            self.engine.SetSource(&bstr)?;
            let _ = self.engine.Load();
            if !self.is_effectively_paused() {
                let _ = self.engine.Play();
            }
        }
        self.update_layout();
        Ok(())
    }

    pub fn apply_settings(
        &mut self,
        fit_mode: VideoFitMode,
        playback_rate: f64,
        volume: f64,
        muted: bool,
    ) {
        self.fit_mode = fit_mode;
        unsafe {
            let _ = self.engine.SetDefaultPlaybackRate(playback_rate);
            let _ = self.engine.SetPlaybackRate(playback_rate);
            let _ = self.engine.SetVolume(volume.clamp(0.0, 1.0));
            let _ = self.engine.SetMuted(muted);
        }
        self.update_layout();
    }

    pub fn set_user_paused(&mut self, paused: bool) {
        self.user_paused = paused;
        self.sync_play_state();
    }

    pub fn set_auto_paused(&mut self, paused: bool) {
        if self.auto_paused != paused {
            self.auto_paused = paused;
            self.sync_play_state();
        }
    }

    pub fn on_ready(&self) {
        self.update_layout();
        self.sync_play_state();
    }

    pub fn is_effectively_paused(&self) -> bool {
        self.user_paused || self.auto_paused
    }

    fn sync_play_state(&self) {
        if self.current_source.is_empty() {
            return;
        }
        unsafe {
            if self.is_effectively_paused() {
                let _ = self.engine.Pause();
            } else {
                let _ = self.engine.Play();
            }
        }
    }

    pub fn update_layout(&self) {
        let mut dst = RECT::default();
        unsafe {
            if GetClientRect(self.target_hwnd, &mut dst).is_err() {
                return;
            }
        }
        let dst_w = (dst.right - dst.left).max(1) as f64;
        let dst_h = (dst.bottom - dst.top).max(1) as f64;

        let mut src_norm = MFVideoNormalizedRect {
            left: 0.0,
            top: 0.0,
            right: 1.0,
            bottom: 1.0,
        };
        let mut final_dst = dst;

        let mut vw = 0u32;
        let mut vh = 0u32;
        let has_dims =
            unsafe { self.engine.GetNativeVideoSize(Some(&mut vw), Some(&mut vh)).is_ok() }
                && vw > 0
                && vh > 0;

        if has_dims {
            let vid_aspect = vw as f64 / vh as f64;
            let dst_aspect = dst_w / dst_h;
            match self.fit_mode {
                VideoFitMode::Fill => {
                    if vid_aspect > dst_aspect {
                        let keep = (dst_aspect / vid_aspect) as f32;
                        let margin = (1.0 - keep) * 0.5;
                        src_norm.left = margin;
                        src_norm.right = 1.0 - margin;
                    } else if vid_aspect < dst_aspect {
                        let keep = (vid_aspect / dst_aspect) as f32;
                        let margin = (1.0 - keep) * 0.5;
                        src_norm.top = margin;
                        src_norm.bottom = 1.0 - margin;
                    }
                }
                VideoFitMode::Fit => {
                    if vid_aspect > dst_aspect {
                        let scaled_h = (dst_w / vid_aspect).round() as i32;
                        let top = ((dst_h as i32 - scaled_h) / 2).max(0);
                        final_dst.top = top;
                        final_dst.bottom = top + scaled_h;
                    } else if vid_aspect < dst_aspect {
                        let scaled_w = (dst_h * vid_aspect).round() as i32;
                        let left = ((dst_w as i32 - scaled_w) / 2).max(0);
                        final_dst.left = left;
                        final_dst.right = left + scaled_w;
                    }
                }
                VideoFitMode::Stretch => {}
            }
        }

        let border = MFARGB {
            rgbBlue: 0,
            rgbGreen: 0,
            rgbRed: 0,
            rgbAlpha: 255,
        };
        unsafe {
            let _ = self.engine.UpdateVideoStream(
                Some(&src_norm as *const MFVideoNormalizedRect),
                Some(&final_dst as *const RECT),
                Some(&border as *const MFARGB),
            );
        }
    }

    pub fn current_source(&self) -> &str {
        &self.current_source
    }
}

impl Drop for MediaPlayer {
    fn drop(&mut self) {
        unsafe {
            let _ = self.engine.Shutdown();
        }
    }
}
