use serde_json::{json, Value};
use std::ffi::c_void;
use std::io::{BufRead, BufReader, Write};
use std::net::{TcpListener, TcpStream};
use std::sync::{mpsc, Arc, Mutex};
use windows::core::PCWSTR;
use windows::Win32::Foundation::{CloseHandle, ERROR_PIPE_CONNECTED, HWND, LPARAM, WPARAM};
use windows::Win32::Storage::FileSystem::{FlushFileBuffers, ReadFile, WriteFile, PIPE_ACCESS_DUPLEX};
use windows::Win32::System::Pipes::{
    ConnectNamedPipe, CreateNamedPipeW, DisconnectNamedPipe, PIPE_READMODE_BYTE, PIPE_TYPE_BYTE,
    PIPE_UNLIMITED_INSTANCES, PIPE_WAIT,
};
use windows::Win32::UI::WindowsAndMessaging::{PostMessageW, WM_APP};

pub const WM_WFS_IPC_REQUEST: u32 = WM_APP + 20;
pub const DEFAULT_TCP_PORT: u16 = 47921;

pub struct IpcEnvelope {
    pub request: Value,
    pub reply_tx: mpsc::SyncSender<Value>,
}

pub fn pipe_name_wide() -> Vec<u16> {
    let name = std::env::var("WFS_PIPE_NAME")
        .ok()
        .filter(|s| !s.is_empty())
        .unwrap_or_else(|| "WfsLiveWallpaperEngine_v1".to_string());
    let full = format!("\\\\.\\pipe\\{name}\0");
    full.encode_utf16().collect()
}

pub fn tcp_port() -> u16 {
    std::env::var("WFS_IPC_PORT")
        .ok()
        .and_then(|s| s.parse::<u16>().ok())
        .unwrap_or(DEFAULT_TCP_PORT)
}

pub fn start_ipc_server(
    notify_hwnd: isize,
    tx: mpsc::Sender<IpcEnvelope>,
    status_cache: Arc<Mutex<Value>>,
) {
    // 1. Named Pipe listener
    let tx_pipe = tx.clone();
    let cache_pipe = status_cache.clone();
    std::thread::Builder::new()
        .name("wfs-ipc-pipe".to_string())
        .spawn(move || loop {
            let wide = pipe_name_wide();
            let pipe = unsafe {
                CreateNamedPipeW(
                    PCWSTR(wide.as_ptr()),
                    PIPE_ACCESS_DUPLEX,
                    PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT,
                    PIPE_UNLIMITED_INSTANCES,
                    4096,
                    4096,
                    0,
                    None,
                )
            };
            if pipe.is_invalid() {
                std::thread::sleep(std::time::Duration::from_millis(150));
                continue;
            }

            let connected = match unsafe { ConnectNamedPipe(pipe, None) } {
                Ok(()) => true,
                Err(err) => err.code() == ERROR_PIPE_CONNECTED.to_hresult(),
            };
            if !connected {
                unsafe {
                    let _ = CloseHandle(pipe);
                }
                continue;
            }

            let tx_clone = tx_pipe.clone();
            let cache_clone = cache_pipe.clone();
            let pipe_raw = pipe.0 as isize;
            std::thread::spawn(move || {
                handle_pipe_client(pipe_raw, notify_hwnd, tx_clone, cache_clone);
            });
        })
        .ok();

    // 2. Loopback TCP fallback listener (127.0.0.1:47921)
    let port = tcp_port();
    std::thread::Builder::new()
        .name("wfs-ipc-tcp".to_string())
        .spawn(move || {
            let Ok(listener) = TcpListener::bind(("127.0.0.1", port)) else {
                return;
            };
            for stream in listener.incoming().flatten() {
                let tx_clone = tx.clone();
                let cache_clone = status_cache.clone();
                std::thread::spawn(move || {
                    handle_tcp_client(stream, notify_hwnd, tx_clone, cache_clone);
                });
            }
        })
        .ok();
}

fn dispatch_request(
    req_str: &str,
    notify_hwnd: isize,
    tx: &mpsc::Sender<IpcEnvelope>,
    status_cache: &Arc<Mutex<Value>>,
) -> Value {
    let Ok(req_val) = serde_json::from_str::<Value>(req_str.trim()) else {
        return json!({ "ok": false, "error": "Invalid JSON" });
    };

    let cmd = req_val.get("cmd").and_then(|v| v.as_str()).unwrap_or("");
    if cmd == "ping" {
        return json!({ "ok": true, "engine": "rust-mf-dx11" });
    }
    if cmd == "status" {
        if let Ok(guard) = status_cache.lock() {
            return guard.clone();
        }
    }

    let (reply_tx, reply_rx) = mpsc::sync_channel(1);
    if tx
        .send(IpcEnvelope {
            request: req_val,
            reply_tx,
        })
        .is_ok()
    {
        unsafe {
            let _ = PostMessageW(
                HWND(notify_hwnd as *mut _),
                WM_WFS_IPC_REQUEST,
                WPARAM(0),
                LPARAM(0),
            );
        }
        reply_rx
            .recv_timeout(std::time::Duration::from_secs(3))
            .unwrap_or_else(|_| json!({ "ok": false, "error": "Timeout" }))
    } else {
        json!({ "ok": false, "error": "Engine shutting down" })
    }
}

fn handle_pipe_client(
    pipe_raw: isize,
    notify_hwnd: isize,
    tx: mpsc::Sender<IpcEnvelope>,
    status_cache: Arc<Mutex<Value>>,
) {
    let pipe = windows::Win32::Foundation::HANDLE(pipe_raw as *mut c_void);
    let mut line_bytes: Vec<u8> = Vec::with_capacity(512);
    let mut buf = [0u8; 512];

    loop {
        let mut read = 0u32;
        let ok = unsafe { ReadFile(pipe, Some(&mut buf), Some(&mut read), None).is_ok() };
        if !ok || read == 0 {
            break;
        }
        let slice = &buf[..read as usize];
        if let Some(pos) = slice.iter().position(|&b| b == b'\n') {
            line_bytes.extend_from_slice(&slice[..pos]);
            break;
        }
        line_bytes.extend_from_slice(slice);
        if line_bytes.len() > 65536 {
            break;
        }
    }

    let response = match String::from_utf8(line_bytes) {
        Ok(req_str) => dispatch_request(&req_str, notify_hwnd, &tx, &status_cache),
        Err(_) => json!({ "ok": false, "error": "Invalid UTF-8" }),
    };

    let mut out = serde_json::to_string(&response).unwrap_or_else(|_| "{\"ok\":false}".to_string());
    out.push('\n');
    let mut written = 0u32;
    unsafe {
        let _ = WriteFile(pipe, Some(out.as_bytes()), Some(&mut written), None);
        let _ = FlushFileBuffers(pipe);
        let _ = DisconnectNamedPipe(pipe);
        let _ = CloseHandle(pipe);
    }
}

fn handle_tcp_client(
    mut stream: TcpStream,
    notify_hwnd: isize,
    tx: mpsc::Sender<IpcEnvelope>,
    status_cache: Arc<Mutex<Value>>,
) {
    let _ = stream.set_read_timeout(Some(std::time::Duration::from_secs(2)));
    let _ = stream.set_write_timeout(Some(std::time::Duration::from_secs(2)));
    let mut line = String::new();
    let Ok(cloned) = stream.try_clone() else {
        return;
    };
    let mut reader = BufReader::new(cloned);
    if reader.read_line(&mut line).is_err() || line.trim().is_empty() {
        return;
    }
    let response = dispatch_request(&line, notify_hwnd, &tx, &status_cache);
    let mut out = serde_json::to_string(&response).unwrap_or_else(|_| "{\"ok\":false}".to_string());
    out.push('\n');
    let _ = stream.write_all(out.as_bytes());
    let _ = stream.flush();
}
