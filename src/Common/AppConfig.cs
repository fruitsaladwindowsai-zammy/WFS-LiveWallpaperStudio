using System;
using System.Collections.Generic;
using System.IO;

namespace WfsLiveWallpaper.Common
{
    public enum VideoFitMode
    {
        Fill = 0,
        Fit = 1,
        Stretch = 2
    }

    public class WallpaperItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string FilePath { get; set; }
        public string SourceUrl { get; set; }
        public string SourceSite { get; set; }
        public string Category { get; set; }
        public bool Favorite { get; set; }
        public long FileSizeBytes { get; set; }
        public string AddedUtc { get; set; }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>
            {
                { "id", Id ?? "" },
                { "title", Title ?? "" },
                { "filePath", FilePath ?? "" },
                { "sourceUrl", SourceUrl ?? "" },
                { "sourceSite", SourceSite ?? "Local" },
                { "category", Category ?? "Custom" },
                { "favorite", Favorite },
                { "fileSizeBytes", FileSizeBytes },
                { "addedUtc", AddedUtc ?? DateTime.UtcNow.ToString("o") }
            };
        }

        public static WallpaperItem FromDict(Dictionary<string, object> d)
        {
            if (d == null) return null;
            return new WallpaperItem
            {
                Id = MiniJson.GetString(d, "id", Guid.NewGuid().ToString("N")),
                Title = MiniJson.GetString(d, "title", "Untitled Wallpaper"),
                FilePath = MiniJson.GetString(d, "filePath", ""),
                SourceUrl = MiniJson.GetString(d, "sourceUrl", ""),
                SourceSite = MiniJson.GetString(d, "sourceSite", "Local"),
                Category = MiniJson.GetString(d, "category", "Custom"),
                Favorite = MiniJson.GetBool(d, "favorite", false),
                FileSizeBytes = MiniJson.GetLong(d, "fileSizeBytes", 0),
                AddedUtc = MiniJson.GetString(d, "addedUtc", DateTime.UtcNow.ToString("o"))
            };
        }
    }

    public class AppConfig
    {
        public bool SyncMonitors { get; set; }
        public string GlobalWallpaperPath { get; set; }
        public Dictionary<string, string> MonitorWallpapers { get; set; }
        public string FitMode { get; set; }
        public double PlaybackRate { get; set; }
        public double Volume { get; set; }
        public bool Muted { get; set; }
        public int DimPercent { get; set; }
        public bool PauseOnFullscreen { get; set; }
        public bool PauseOnMaximized { get; set; }
        public bool PauseOnBattery { get; set; }
        public bool PauseOnLock { get; set; }
        public bool SyncLockScreen { get; set; }
        public bool AutoStart { get; set; }
        public string PexelsApiKey { get; set; }
        public string PixabayApiKey { get; set; }

        public AppConfig()
        {
            SyncMonitors = true;
            GlobalWallpaperPath = "";
            MonitorWallpapers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            FitMode = "Fill";
            PlaybackRate = 1.0;
            Volume = 0.0;
            Muted = true;
            DimPercent = 0;
            PauseOnFullscreen = true;
            PauseOnMaximized = false;
            PauseOnBattery = true;
            PauseOnLock = true;
            SyncLockScreen = true;
            AutoStart = false;
            PexelsApiKey = "";
            PixabayApiKey = "";
        }

        public static string BaseDataDir
        {
            get
            {
                string overrideDir = Environment.GetEnvironmentVariable("WFS_DATA_DIR");
                if (!string.IsNullOrEmpty(overrideDir)) return overrideDir;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WFS-LiveWallpaper");
            }
        }

        public static string WallpapersDir { get { return Path.Combine(BaseDataDir, "Wallpapers"); } }
        public static string ConfigPath { get { return Path.Combine(BaseDataDir, "config.json"); } }
        public static string LibraryPath { get { return Path.Combine(BaseDataDir, "library.json"); } }

        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(BaseDataDir);
            Directory.CreateDirectory(WallpapersDir);
        }

        public static AppConfig Load()
        {
            EnsureDirectories();
            var cfg = new AppConfig();
            if (!File.Exists(ConfigPath)) return cfg;
            try
            {
                var d = MiniJson.DeserializeObject(File.ReadAllText(ConfigPath));
                if (d == null) return cfg;
                cfg.SyncMonitors = MiniJson.GetBool(d, "syncMonitors", true);
                cfg.GlobalWallpaperPath = MiniJson.GetString(d, "globalWallpaperPath", "");
                cfg.FitMode = MiniJson.GetString(d, "fitMode", "Fill");
                cfg.PlaybackRate = Clamp(MiniJson.GetDouble(d, "playbackRate", 1.0), 0.25, 2.0);
                cfg.Volume = Clamp(MiniJson.GetDouble(d, "volume", 0.0), 0.0, 1.0);
                cfg.Muted = MiniJson.GetBool(d, "muted", true);
                cfg.DimPercent = (int)Clamp(MiniJson.GetInt(d, "dimPercent", 0), 0, 80);
                cfg.PauseOnFullscreen = MiniJson.GetBool(d, "pauseOnFullscreen", true);
                cfg.PauseOnMaximized = MiniJson.GetBool(d, "pauseOnMaximized", false);
                cfg.PauseOnBattery = MiniJson.GetBool(d, "pauseOnBattery", true);
                cfg.PauseOnLock = MiniJson.GetBool(d, "pauseOnLock", true);
                cfg.SyncLockScreen = MiniJson.GetBool(d, "syncLockScreen", true);
                cfg.AutoStart = MiniJson.GetBool(d, "autoStart", false);
                cfg.PexelsApiKey = MiniJson.GetString(d, "pexelsApiKey", "");
                cfg.PixabayApiKey = MiniJson.GetString(d, "pixabayApiKey", "");

                object mw;
                if (d.TryGetValue("monitorWallpapers", out mw) && mw is Dictionary<string, object>)
                {
                    foreach (var kv in (Dictionary<string, object>)mw)
                        cfg.MonitorWallpapers[kv.Key] = kv.Value == null ? "" : kv.Value.ToString();
                }
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            EnsureDirectories();
            var d = ToDict();
            File.WriteAllText(ConfigPath, MiniJson.Serialize(d, true));
        }

        public Dictionary<string, object> ToDict()
        {
            var mw = new Dictionary<string, object>();
            foreach (var kv in MonitorWallpapers) mw[kv.Key] = kv.Value ?? "";
            return new Dictionary<string, object>
            {
                { "syncMonitors", SyncMonitors },
                { "globalWallpaperPath", GlobalWallpaperPath ?? "" },
                { "monitorWallpapers", mw },
                { "fitMode", FitMode ?? "Fill" },
                { "playbackRate", PlaybackRate },
                { "volume", Volume },
                { "muted", Muted },
                { "dimPercent", DimPercent },
                { "pauseOnFullscreen", PauseOnFullscreen },
                { "pauseOnMaximized", PauseOnMaximized },
                { "pauseOnBattery", PauseOnBattery },
                { "pauseOnLock", PauseOnLock },
                { "syncLockScreen", SyncLockScreen },
                { "autoStart", AutoStart },
                { "pexelsApiKey", PexelsApiKey ?? "" },
                { "pixabayApiKey", PixabayApiKey ?? "" }
            };
        }

        public static List<WallpaperItem> LoadLibrary()
        {
            EnsureDirectories();
            var list = new List<WallpaperItem>();
            if (!File.Exists(LibraryPath)) return list;
            try
            {
                var arr = MiniJson.Deserialize(File.ReadAllText(LibraryPath)) as List<object>;
                if (arr != null)
                {
                    foreach (object o in arr)
                    {
                        var item = WallpaperItem.FromDict(o as Dictionary<string, object>);
                        if (item != null && !string.IsNullOrEmpty(item.FilePath))
                            list.Add(item);
                    }
                }
            }
            catch { }
            return list;
        }

        public static void SaveLibrary(List<WallpaperItem> items)
        {
            EnsureDirectories();
            var arr = new List<object>();
            foreach (var item in items) arr.Add(item.ToDict());
            File.WriteAllText(LibraryPath, MiniJson.Serialize(arr, true));
        }

        public static VideoFitMode ParseFitMode(string s)
        {
            if (string.Equals(s, "Fit", StringComparison.OrdinalIgnoreCase)) return VideoFitMode.Fit;
            if (string.Equals(s, "Stretch", StringComparison.OrdinalIgnoreCase)) return VideoFitMode.Stretch;
            return VideoFitMode.Fill;
        }

        private static double Clamp(double v, double min, double max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
