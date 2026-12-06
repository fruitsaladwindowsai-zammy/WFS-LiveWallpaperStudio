use crate::config::AppConfig;
use std::path::Path;
use windows::core::{Interface, Result, HSTRING};
use windows::Storage::FileProperties::{ThumbnailMode, ThumbnailOptions};
use windows::Storage::StorageFile;
use windows::Storage::Streams::{DataReader, IInputStream};
use windows::System::UserProfile::LockScreen;
use windows::Win32::System::WinRT::{RoInitialize, RoUninitialize, RO_INIT_MULTITHREADED};

/// Extracts a high-resolution frame from `video_path` using Windows Shell's GPU video
/// thumbnailer and sets it as the Windows Lock Screen image via `LockScreen::SetImageFileAsync`.
pub fn sync_lock_screen_in_background(video_path: String) {
    if video_path.is_empty()
        || video_path.starts_with("http://")
        || video_path.starts_with("https://")
        || !Path::new(&video_path).exists()
    {
        return;
    }

    std::thread::Builder::new()
        .name("wfs-lockscreen-sync".to_string())
        .spawn(move || {
            let _ = sync_lock_screen_blocking(&video_path);
        })
        .ok();
}

pub fn sync_lock_screen_blocking(video_path: &str) -> Result<()> {
    unsafe {
        let init_hr = RoInitialize(RO_INIT_MULTITHREADED);
        let res = sync_inner(video_path);
        if init_hr.is_ok() {
            RoUninitialize();
        }
        res
    }
}

fn sync_inner(video_path: &str) -> Result<()> {
    let video_file = StorageFile::GetFileFromPathAsync(&HSTRING::from(video_path))?.get()?;
    let thumb = video_file
        .GetThumbnailAsync(
            ThumbnailMode::VideosView,
            1920,
            ThumbnailOptions::ResizeThumbnail,
        )?
        .get()?;

    let size = thumb.Size()? as u32;
    if size == 0 {
        return Ok(());
    }

    let input: IInputStream = thumb.cast()?;
    let reader = DataReader::CreateDataReader(&input)?;
    let loaded = reader.LoadAsync(size)?.get()?;
    let mut buf = vec![0u8; loaded as usize];
    reader.ReadBytes(&mut buf)?;

    let ext = if buf.starts_with(&[0x89, 0x50, 0x4E, 0x47]) {
        "png"
    } else {
        "jpg"
    };
    AppConfig::ensure_dirs();
    let snap_path = AppConfig::base_data_dir().join(format!("lockscreen_snapshot.{ext}"));
    if std::fs::write(&snap_path, &buf).is_err() {
        return Ok(());
    }

    let snap_str = snap_path.to_string_lossy().to_string();
    let snap_file = StorageFile::GetFileFromPathAsync(&HSTRING::from(snap_str))?.get()?;
    LockScreen::SetImageFileAsync(&snap_file)?.get()?;
    Ok(())
}
