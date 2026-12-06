using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WfsLiveWallpaper.Common;

namespace WfsStudio
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 16;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new StudioForm());
        }
    }

    public sealed class StudioForm : Form
    {
        private readonly WebView2 _studioWebView;
        private readonly Timer _statusTimer;
        private readonly string _uiDir;
        private bool _statusBusy;
        private Task<bool> _engineStartTask;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public StudioForm()
        {
            Text = "WFS LiveWallpaper Studio";
            Width = 1280;
            Height = 820;
            MinimumSize = new Size(960, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(9, 10, 13);
            ForeColor = Color.White;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            EnableDarkTitleBar();

            _uiDir = ResolveUiDir();

            _studioWebView = new WebView2
            {
                Dock = DockStyle.Fill,
                AllowExternalDrop = false,
                DefaultBackgroundColor = Color.FromArgb(9, 10, 13)
            };

            Controls.Add(_studioWebView);

            _statusTimer = new Timer { Interval = 2000 };
            _statusTimer.Tick += async (s, e) => await PushEngineStatusAsync();

            Load += async (s, e) => await InitAsync();
            FormClosing += (s, e) => _statusTimer.Stop();
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
            }
            catch { }
        }

        private static string ResolveUiDir()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(exeDir, "ui"),
                Path.GetFullPath(Path.Combine(exeDir, "..", "src", "WfsStudio", "ui")),
                Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "src", "WfsStudio", "ui"))
            };
            foreach (string c in candidates)
            {
                if (Directory.Exists(c) && File.Exists(Path.Combine(c, "index.html")))
                    return c;
            }
            return Path.Combine(exeDir, "ui");
        }

        private static string ResolveEngineExecutable()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(exeDir, "WFS-LiveWallpaper.exe"),
                Path.GetFullPath(Path.Combine(exeDir, "..", "target", "release", "WFS-LiveWallpaper.exe")),
                Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "dist", "WFS-LiveWallpaper.exe")),
                Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "target", "release", "WFS-LiveWallpaper.exe"))
            };
            foreach (string bin in candidates)
            {
                if (File.Exists(bin)) return bin;
            }
            return null;
        }

        private async Task InitAsync()
        {
            AppConfig.EnsureDirectories();

            string userData = Path.Combine(AppConfig.BaseDataDir, "WebView2Cache");
            var env = await CoreWebView2Environment.CreateAsync(null, userData);

            await _studioWebView.EnsureCoreWebView2Async(env);
            var core = _studioWebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = true;

            core.SetVirtualHostNameToFolderMapping(
                "wfs.local",
                _uiDir,
                CoreWebView2HostResourceAccessKind.Allow);

            core.SetVirtualHostNameToFolderMapping(
                "media.local",
                AppConfig.WallpapersDir,
                CoreWebView2HostResourceAccessKind.Allow);

            core.WebMessageReceived += OnStudioWebMessage;
            core.NavigationCompleted += async (s, e) =>
            {
                await PushInitialStateAsync();
                _statusTimer.Start();
            };

            core.Navigate("https://wfs.local/index.html");

            // Start engine in background without blocking Studio startup
            var _ = EnsureEngineStartedAsync(false);
        }

        private Task<bool> EnsureEngineStartedAsync(bool notifyFailure)
        {
            if (_engineStartTask != null && !_engineStartTask.IsCompleted)
                return _engineStartTask;
            _engineStartTask = EnsureEngineStartedCoreAsync(notifyFailure);
            return _engineStartTask;
        }

        private async Task<bool> EnsureEngineStartedCoreAsync(bool notifyFailure)
        {
            bool alive = await Task.Run(() => IpcProtocol.IsEngineRunning());
            if (alive) return true;

            // If an existing WFS-LiveWallpaper process is running but unresponsive, wait up to 2s before recycling it.
            var existing = Process.GetProcessesByName("WFS-LiveWallpaper");
            if (existing.Length > 0)
            {
                for (int w = 0; w < 8; w++)
                {
                    await Task.Delay(250);
                    if (await Task.Run(() => IpcProtocol.IsEngineRunning()))
                        return true;
                }

                foreach (var p in existing)
                {
                    try
                    {
                        p.Kill();
                        p.WaitForExit(1000);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }

            string bin = ResolveEngineExecutable();
            if (string.IsNullOrEmpty(bin))
            {
                if (notifyFailure)
                {
                    SendToUi("engineError", new Dictionary<string, object>
                    {
                        { "message", "WFS-LiveWallpaper.exe was not found next to WfsStudio.exe. Run build.ps1 first." }
                    });
                }
                return false;
            }

            Process proc = null;
            try
            {
                proc = Process.Start(new ProcessStartInfo
                {
                    FileName = bin,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(bin)
                });
            }
            catch (Exception ex)
            {
                if (notifyFailure)
                {
                    SendToUi("engineError", new Dictionary<string, object>
                    {
                        { "message", "Failed to launch background engine: " + ex.Message }
                    });
                }
                return false;
            }

            // Wait up to 4 seconds for IPC to become responsive
            for (int i = 0; i < 16; i++)
            {
                await Task.Delay(250);
                if (await Task.Run(() => IpcProtocol.IsEngineRunning()))
                {
                    await PushEngineStatusAsync();
                    return true;
                }
                if (proc != null && proc.HasExited)
                    break;
            }

            if (notifyFailure)
            {
                string logHint = "";
                try
                {
                    string logPath = Path.Combine(AppConfig.BaseDataDir, "engine.log");
                    if (File.Exists(logPath))
                    {
                        string[] lines = File.ReadAllLines(logPath);
                        if (lines.Length > 0) logHint = " | log: " + lines[lines.Length - 1];
                    }
                }
                catch { }

                string exitHint = (proc != null && proc.HasExited) ? " (exited code " + proc.ExitCode + ")" : " (still running)";
                SendToUi("engineError", new Dictionary<string, object>
                {
                    { "message", "Engine did not respond on IPC" + exitHint + logHint }
                });
            }
            return false;
        }

        private void RegisterLibraryItem(string filePath, string sourceUrl, string sourceSite, string category, string customTitle = null)
        {
            var items = AppConfig.LoadLibrary();
            foreach (var existing in items)
            {
                if (string.Equals(existing.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            var fi = new FileInfo(filePath);
            string title = !string.IsNullOrWhiteSpace(customTitle)
                ? customTitle
                : Path.GetFileNameWithoutExtension(filePath).Replace('_', ' ').Replace('-', ' ');

            items.Insert(0, new WallpaperItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = title,
                FilePath = filePath,
                SourceUrl = sourceUrl ?? "",
                SourceSite = sourceSite ?? "Local",
                Category = category ?? "Custom",
                Favorite = false,
                FileSizeBytes = fi.Exists ? fi.Length : 0,
                AddedUtc = DateTime.UtcNow.ToString("o")
            });
            AppConfig.SaveLibrary(items);
        }

        private async void OnStudioWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            Dictionary<string, object> msg;
            try
            {
                msg = MiniJson.DeserializeObject(args.WebMessageAsJson);
            }
            catch
            {
                return;
            }
            if (msg == null) return;

            string action = MiniJson.GetString(msg, "action", "");
            switch (action)
            {
                case "getState":
                    await PushInitialStateAsync();
                    break;

                case "fetchFeed":
                {
                    string reqId = MiniJson.GetString(msg, "requestId", "");
                    string source = MiniJson.GetString(msg, "source", "all");
                    string category = MiniJson.GetString(msg, "category", "trending");
                    string query = MiniJson.GetString(msg, "query", "");
                    int page = MiniJson.GetInt(msg, "page", 1);
                    int pageCount = MiniJson.GetInt(msg, "pageCount", 1);
                    var items = await WallpaperFeedService.FetchFeedAsync(source, category, query, page, pageCount);
                    var arr = new List<object>();
                    foreach (var it in items) arr.Add(it.ToDict());
                    SendToUi("feedResult", new Dictionary<string, object>
                    {
                        { "requestId", reqId },
                        { "source", source },
                        { "category", category },
                        { "query", query },
                        { "page", Math.Max(1, page) },
                        { "pageCount", Math.Max(1, pageCount) },
                        { "hasMore", items.Count > 0 },
                        { "items", arr }
                    });
                    break;
                }

                case "resolveDetail":
                {
                    string reqId = MiniJson.GetString(msg, "requestId", "");
                    string source = MiniJson.GetString(msg, "source", "");
                    string detailUrl = MiniJson.GetString(msg, "detailUrl", "");
                    string dlUrl = MiniJson.GetString(msg, "downloadUrl", "");
                    string pvUrl = MiniJson.GetString(msg, "previewVideoUrl", "");
                    var resolved = await WallpaperFeedService.ResolveDetailAsync(source, detailUrl, dlUrl, pvUrl);
                    resolved["requestId"] = reqId;
                    SendToUi("detailResolved", resolved);
                    break;
                }

                case "downloadAndApplyRemote":
                {
                    string source = MiniJson.GetString(msg, "source", "Web");
                    string detailUrl = MiniJson.GetString(msg, "detailUrl", "");
                    string dlUrl = MiniJson.GetString(msg, "downloadUrl", "");
                    string pvUrl = MiniJson.GetString(msg, "previewVideoUrl", "");
                    string title = MiniJson.GetString(msg, "title", "");
                    bool applyAfter = MiniJson.GetBool(msg, "apply", true);

                    if (string.IsNullOrEmpty(dlUrl))
                    {
                        var resolved = await WallpaperFeedService.ResolveDetailAsync(source, detailUrl, dlUrl, pvUrl);
                        dlUrl = MiniJson.GetString(resolved, "downloadUrl", "");
                    }
                    await DownloadDirectVideoAsync(dlUrl, title, source, detailUrl, "Downloaded", applyAfter);
                    break;
                }

                case "applyWallpaper":
                {
                    string path = MiniJson.GetString(msg, "path", "");
                    string monitor = MiniJson.GetString(msg, "monitor", "");
                    await ApplyWallpaperAsync(path, monitor);
                    break;
                }

                case "togglePause":
                    await SendEngineCommandAsync("toggle_pause", null, 1000);
                    await PushEngineStatusAsync();
                    break;

                case "saveSettings":
                {
                    var cfgObj = msg.ContainsKey("config") ? msg["config"] as Dictionary<string, object> : null;
                    if (cfgObj != null)
                    {
                        var cfg = AppConfig.Load();
                        cfg.SyncMonitors = MiniJson.GetBool(cfgObj, "syncMonitors", cfg.SyncMonitors);
                        cfg.FitMode = MiniJson.GetString(cfgObj, "fitMode", cfg.FitMode);
                        cfg.PlaybackRate = MiniJson.GetDouble(cfgObj, "playbackRate", cfg.PlaybackRate);
                        cfg.Volume = MiniJson.GetDouble(cfgObj, "volume", cfg.Volume);
                        cfg.Muted = MiniJson.GetBool(cfgObj, "muted", cfg.Muted);
                        cfg.DimPercent = MiniJson.GetInt(cfgObj, "dimPercent", cfg.DimPercent);
                        cfg.PauseOnFullscreen = MiniJson.GetBool(cfgObj, "pauseOnFullscreen", cfg.PauseOnFullscreen);
                        cfg.PauseOnMaximized = MiniJson.GetBool(cfgObj, "pauseOnMaximized", cfg.PauseOnMaximized);
                        cfg.PauseOnBattery = MiniJson.GetBool(cfgObj, "pauseOnBattery", cfg.PauseOnBattery);
                        cfg.PauseOnLock = MiniJson.GetBool(cfgObj, "pauseOnLock", cfg.PauseOnLock);
                        cfg.SyncLockScreen = MiniJson.GetBool(cfgObj, "syncLockScreen", cfg.SyncLockScreen);
                        cfg.AutoStart = MiniJson.GetBool(cfgObj, "autoStart", cfg.AutoStart);
                        cfg.PexelsApiKey = MiniJson.GetString(cfgObj, "pexelsApiKey", cfg.PexelsApiKey);
                        cfg.PixabayApiKey = MiniJson.GetString(cfgObj, "pixabayApiKey", cfg.PixabayApiKey);
                        cfg.Save();
                        await SendEngineCommandAsync("update_settings", new Dictionary<string, object> { { "config", cfg.ToDict() } }, 1200);
                        await PushInitialStateAsync();
                    }
                    break;
                }

                case "importLocalFiles":
                    await ImportLocalDialogAsync();
                    break;

                case "downloadUrl":
                {
                    string url = MiniJson.GetString(msg, "url", "");
                    string title = MiniJson.GetString(msg, "title", "");
                    bool applyAfter = MiniJson.GetBool(msg, "apply", true);
                    string host = "Web";
                    try { host = new Uri(url).Host; } catch { }
                    await DownloadDirectVideoAsync(url, title, host, url, "Downloaded", applyAfter);
                    break;
                }

                case "toggleFavorite":
                {
                    string id = MiniJson.GetString(msg, "id", "");
                    var items = AppConfig.LoadLibrary();
                    foreach (var it in items)
                    {
                        if (it.Id == id) { it.Favorite = !it.Favorite; break; }
                    }
                    AppConfig.SaveLibrary(items);
                    PushLibrary();
                    break;
                }

                case "deleteWallpaper":
                {
                    string id = MiniJson.GetString(msg, "id", "");
                    bool deleteFile = MiniJson.GetBool(msg, "deleteFile", false);
                    var items = AppConfig.LoadLibrary();
                    WallpaperItem target = null;
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i].Id == id)
                        {
                            target = items[i];
                            items.RemoveAt(i);
                            break;
                        }
                    }
                    AppConfig.SaveLibrary(items);
                    if (deleteFile && target != null && File.Exists(target.FilePath))
                    {
                        try { File.Delete(target.FilePath); } catch { }
                    }
                    PushLibrary();
                    break;
                }

                case "openWallpapersFolder":
                    Process.Start("explorer.exe", AppConfig.WallpapersDir);
                    break;

                case "openExternalUrl":
                {
                    string url = MiniJson.GetString(msg, "url", "");
                    if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    {
                        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
                    }
                    break;
                }

                case "startEngine":
                    await EnsureEngineStartedAsync(true);
                    await PushEngineStatusAsync();
                    break;

                case "restartEngine":
                    await SendEngineCommandAsync("quit", null, 500);
                    await Task.Delay(350);
                    await EnsureEngineStartedAsync(true);
                    await PushEngineStatusAsync();
                    break;
            }
        }

        private async Task ImportLocalDialogAsync()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Select Video Wallpapers or Packages";
                ofd.Multiselect = true;
                ofd.Filter = "Wallpapers & Packages (*.mp4;*.mov;*.webm;*.mkv;*.m4v;*.wmv;*.zip;*.mlw)|*.mp4;*.mov;*.webm;*.mkv;*.m4v;*.wmv;*.zip;*.mlw|All Files (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    string last = null;
                    foreach (string f in ofd.FileNames)
                        last = ImportFileIntoLibrary(f, true);
                    PushLibrary();
                    if (!string.IsNullOrEmpty(last))
                        await ApplyWallpaperAsync(last, "");
                }
            }
        }

        private string ImportFileIntoLibrary(string sourcePath, bool copyToLibrary)
        {
            if (!File.Exists(sourcePath)) return null;
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            string finalPath = null;

            if (ext == ".zip" || ext == ".mlw")
            {
                finalPath = UnpackWallpaperPackage(sourcePath, false);
                if (string.IsNullOrEmpty(finalPath))
                {
                    SendToUi("engineError", new Dictionary<string, object>
                    {
                        { "title", "Import Failed" },
                        { "message", "Could not find a supported video stream inside " + Path.GetFileName(sourcePath) }
                    });
                    return null;
                }
            }
            else if (copyToLibrary)
            {
                string name = SanitizeFileName(Path.GetFileName(sourcePath));
                string target = Path.Combine(AppConfig.WallpapersDir, name);
                if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                {
                    target = UniqueFilePath(target);
                    File.Copy(sourcePath, target, false);
                }
                finalPath = target;
            }
            else
            {
                finalPath = sourcePath;
            }

            string srcSite = ext == ".mlw" ? "MyLiveWallpapers" : "Local Import";
            RegisterLibraryItem(finalPath, "", srcSite, "Custom");
            return finalPath;
        }

        private async Task DownloadDirectVideoAsync(string url, string title, string sourceSite, string referer, string category, bool applyAfter)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                SendToUi("downloadProgress", new Dictionary<string, object>
                {
                    { "id", Guid.NewGuid().ToString("N") },
                    { "fileName", title ?? "Wallpaper" },
                    { "state", "failed" },
                    { "error", "No direct video URL found for this item." }
                });
                return;
            }

            string dlId = Guid.NewGuid().ToString("N");
            string fileName = !string.IsNullOrWhiteSpace(title)
                ? SanitizeFileName(title) + ".mp4"
                : "wallpaper_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".mp4";
            try
            {
                var u = new Uri(url);
                string seg = Path.GetFileName(u.AbsolutePath);
                if (!string.IsNullOrWhiteSpace(seg) && (seg.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || seg.EndsWith(".webm", StringComparison.OrdinalIgnoreCase) || seg.EndsWith(".mov", StringComparison.OrdinalIgnoreCase) || seg.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                    fileName = SanitizeFileName(seg);
                else if (url.IndexOf(".webm", StringComparison.OrdinalIgnoreCase) >= 0 && fileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                    fileName = Path.ChangeExtension(fileName, ".webm");
            }
            catch { }

            string destPath = UniqueFilePath(Path.Combine(AppConfig.WallpapersDir, fileName));
            SendToUi("downloadProgress", new Dictionary<string, object>
            {
                { "id", dlId },
                { "fileName", string.IsNullOrWhiteSpace(title) ? Path.GetFileName(destPath) : title },
                { "received", 0L },
                { "total", 0L },
                { "state", "in_progress" }
            });

            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                    if (!string.IsNullOrEmpty(referer))
                        wc.Headers.Add("Referer", referer);

                    long lastEmitMs = 0;
                    var sw = Stopwatch.StartNew();
                    wc.DownloadProgressChanged += (s, e) =>
                    {
                        if (sw.ElapsedMilliseconds - lastEmitMs < 120 && e.ProgressPercentage < 100)
                            return;
                        lastEmitMs = sw.ElapsedMilliseconds;
                        BeginInvoke((Action)(() =>
                        {
                            SendToUi("downloadProgress", new Dictionary<string, object>
                            {
                                { "id", dlId },
                                { "fileName", string.IsNullOrWhiteSpace(title) ? Path.GetFileName(destPath) : title },
                                { "received", e.BytesReceived },
                                { "total", e.TotalBytesToReceive },
                                { "state", "in_progress" }
                            });
                        }));
                    };
                    await wc.DownloadFileTaskAsync(new Uri(url), destPath);
                }

                string finalVideo = destPath;
                string dlExt = Path.GetExtension(destPath).ToLowerInvariant();
                if (dlExt == ".zip" || dlExt == ".mlw")
                    finalVideo = UnpackWallpaperPackage(destPath, true) ?? destPath;

                RegisterLibraryItem(finalVideo, url, sourceSite, category, title);
                PushLibrary();
                if (applyAfter) await ApplyWallpaperAsync(finalVideo, "");

                SendToUi("downloadProgress", new Dictionary<string, object>
                {
                    { "id", dlId },
                    { "fileName", string.IsNullOrWhiteSpace(title) ? Path.GetFileName(finalVideo) : title },
                    { "filePath", finalVideo },
                    { "state", "completed" }
                });
            }
            catch (Exception ex)
            {
                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { }
                SendToUi("downloadProgress", new Dictionary<string, object>
                {
                    { "id", dlId },
                    { "fileName", string.IsNullOrWhiteSpace(title) ? Path.GetFileName(destPath) : title },
                    { "state", "failed" },
                    { "error", ex.Message }
                });
            }
        }

        private string UnpackWallpaperPackage(string packagePath, bool deleteSourceAfter)
        {
            try
            {
                byte[] header = new byte[12];
                int readBytes = 0;
                using (var fs = File.OpenRead(packagePath))
                    readBytes = fs.Read(header, 0, header.Length);

                // 1) ZIP magic (PK\x03\x04) — handles .zip and zipped .mlw packages
                if (readBytes >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
                {
                    using (ZipArchive archive = ZipFile.OpenRead(packagePath))
                    {
                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            string eExt = Path.GetExtension(entry.Name).ToLowerInvariant();
                            if (eExt == ".mp4" || eExt == ".webm" || eExt == ".mov" || eExt == ".mkv" || eExt == ".m4v")
                            {
                                string outPath = UniqueFilePath(Path.Combine(AppConfig.WallpapersDir, SanitizeFileName(entry.Name)));
                                entry.ExtractToFile(outPath, true);
                                if (deleteSourceAfter) { try { File.Delete(packagePath); } catch { } }
                                return outPath;
                            }
                        }
                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            if (Path.GetExtension(entry.Name).Equals(".mlw", StringComparison.OrdinalIgnoreCase))
                            {
                                string tmpMlw = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mlw");
                                entry.ExtractToFile(tmpMlw, true);
                                string extracted = UnpackWallpaperPackage(tmpMlw, true);
                                if (!string.IsNullOrEmpty(extracted))
                                {
                                    if (deleteSourceAfter) { try { File.Delete(packagePath); } catch { } }
                                    return extracted;
                                }
                            }
                        }
                    }
                    return null;
                }

                // 2) Raw MP4 / ISO-BMFF container ("ftyp" at offset 4) renamed as .mlw
                if (readBytes >= 8 && header[4] == 0x66 && header[5] == 0x74 && header[6] == 0x79 && header[7] == 0x70)
                {
                    string outPath = UniqueFilePath(Path.Combine(AppConfig.WallpapersDir, SanitizeFileName(Path.GetFileNameWithoutExtension(packagePath)) + ".mp4"));
                    File.Copy(packagePath, outPath, false);
                    if (deleteSourceAfter) { try { File.Delete(packagePath); } catch { } }
                    return outPath;
                }

                // 3) Raw WebM / Matroska EBML header (1A 45 DF A3) renamed as .mlw
                if (readBytes >= 4 && header[0] == 0x1A && header[1] == 0x45 && header[2] == 0xDF && header[3] == 0xA3)
                {
                    string outPath = UniqueFilePath(Path.Combine(AppConfig.WallpapersDir, SanitizeFileName(Path.GetFileNameWithoutExtension(packagePath)) + ".webm"));
                    File.Copy(packagePath, outPath, false);
                    if (deleteSourceAfter) { try { File.Delete(packagePath); } catch { } }
                    return outPath;
                }
            }
            catch { }
            return null;
        }

        private async Task ApplyWallpaperAsync(string path, string monitor)
        {
            var cfg = AppConfig.Load();
            if (string.IsNullOrEmpty(monitor) || cfg.SyncMonitors)
                cfg.GlobalWallpaperPath = path;
            else
                cfg.MonitorWallpapers[monitor] = path;
            cfg.Save();

            if (!await Task.Run(() => IpcProtocol.IsEngineRunning()))
                await EnsureEngineStartedAsync(true);

            await SendEngineCommandAsync("apply", new Dictionary<string, object>
            {
                { "path", path },
                { "monitor", monitor ?? "" }
            }, 1500);
            await PushInitialStateAsync();
        }

        private Task<Dictionary<string, object>> SendEngineCommandAsync(string cmd, Dictionary<string, object> payload, int timeoutMs)
        {
            return Task.Run(() =>
            {
                try
                {
                    return IpcProtocol.SendCommand(cmd, payload, timeoutMs);
                }
                catch
                {
                    return new Dictionary<string, object> { { "ok", false }, { "offline", true } };
                }
            });
        }

        private async Task PushInitialStateAsync()
        {
            var cfg = AppConfig.Load();
            PushLibrary();
            SendToUi("config", cfg.ToDict());
            await PushEngineStatusAsync();
        }

        private void PushLibrary()
        {
            var items = AppConfig.LoadLibrary();
            var arr = new List<object>();
            string dirFull = Path.GetFullPath(AppConfig.WallpapersDir).TrimEnd('\\') + "\\";

            foreach (var it in items)
            {
                var d = it.ToDict();
                bool exists = File.Exists(it.FilePath);
                d["exists"] = exists;
                if (exists && Path.GetFullPath(it.FilePath).StartsWith(dirFull, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = Path.GetFullPath(it.FilePath).Substring(dirFull.Length).Replace('\\', '/');
                    d["previewUrl"] = "https://media.local/" + Uri.EscapeUriString(rel);
                }
                else
                {
                    d["previewUrl"] = "";
                }
                arr.Add(d);
            }
            SendToUi("library", new Dictionary<string, object> { { "items", arr } });
        }

        private async Task PushEngineStatusAsync()
        {
            if (_statusBusy) return;
            _statusBusy = true;
            try
            {
                var status = await SendEngineCommandAsync("status", null, 350);
                SendToUi("engineStatus", status);
            }
            finally
            {
                _statusBusy = false;
            }
        }

        private void SendToUi(string type, Dictionary<string, object> data)
        {
            if (_studioWebView.CoreWebView2 == null) return;
            var msg = new Dictionary<string, object>
            {
                { "type", type },
                { "data", data }
            };
            try
            {
                _studioWebView.CoreWebView2.PostWebMessageAsJson(MiniJson.Serialize(msg, false));
            }
            catch { }
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "wallpaper.mp4" : name;
        }

        private static string UniqueFilePath(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string stem = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            int n = 1;
            while (File.Exists(Path.Combine(dir, stem + "_" + n + ext))) n++;
            return Path.Combine(dir, stem + "_" + n + ext);
        }
    }
}
