using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WfsInstaller
{
    internal static class Program
    {
        internal const string AppName = "WFS LiveWallpaper";
        internal const string AppVersion = "1.0.0";
        internal const string PublisherName = "HAZK (fruitsaladwindowsai-zammy)";
        internal const string RepoUrl = "https://github.com/fruitsaladwindowsai-zammy/WFS-LiveWallpaperStudio";
        internal const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WFS-LiveWallpaper";
        internal const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string RunRegValueName = "WfsLiveWallpaper";
        internal const string WebView2BootstrapUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
        internal const string PayloadResourceName = "WfsPayload.zip";

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var opts = CliOptions.Parse(args);

            if (opts.Silent)
            {
                try
                {
                    if (opts.Uninstall)
                    {
                        InstallerCore.PerformUninstall(opts.InstallDir, opts.RemoveUserData, opts.SkipRegistry, opts.SkipStop, null);
                    }
                    else
                    {
                        InstallerCore.PerformInstall(
                            opts.InstallDir,
                            opts.CreateDesktopShortcut,
                            opts.EnableStartup,
                            opts.LaunchAfterInstall,
                            opts.SkipRegistry,
                            opts.SkipStop,
                            null);
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("Setup failed: " + ex.Message);
                    return 1;
                }
            }

            using (var form = new SetupForm(opts))
            {
                Application.Run(form);
            }
            return 0;
        }
    }

    internal sealed class CliOptions
    {
        public bool Uninstall;
        public bool Silent;
        public bool CreateDesktopShortcut = true;
        public bool EnableStartup = true;
        public bool LaunchAfterInstall = true;
        public bool RemoveUserData = false;
        public bool SkipRegistry = false;
        public bool SkipStop = false;
        public string InstallDir = InstallerCore.DefaultInstallDir();

        public static CliOptions Parse(string[] args)
        {
            var opts = new CliOptions();
            string exeName = Path.GetFileName(Assembly.GetExecutingAssembly().Location ?? "");
            if (exeName.IndexOf("Uninstall", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                opts.Uninstall = true;
                opts.InstallDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? opts.InstallDir;
            }

            foreach (var raw in args ?? Array.Empty<string>())
            {
                string a = (raw ?? "").Trim();
                if (a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) || a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Uninstall = true;
                }
                else if (a.Equals("--silent", StringComparison.OrdinalIgnoreCase) || a.Equals("-S", StringComparison.Ordinal) || a.Equals("/S", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Silent = true;
                }
                else if (a.Equals("--no-desktop", StringComparison.OrdinalIgnoreCase))
                {
                    opts.CreateDesktopShortcut = false;
                }
                else if (a.Equals("--no-startup", StringComparison.OrdinalIgnoreCase))
                {
                    opts.EnableStartup = false;
                }
                else if (a.Equals("--no-launch", StringComparison.OrdinalIgnoreCase))
                {
                    opts.LaunchAfterInstall = false;
                }
                else if (a.Equals("--purge-data", StringComparison.OrdinalIgnoreCase))
                {
                    opts.RemoveUserData = true;
                }
                else if (a.Equals("--no-registry", StringComparison.OrdinalIgnoreCase))
                {
                    opts.SkipRegistry = true;
                }
                else if (a.Equals("--no-stop", StringComparison.OrdinalIgnoreCase))
                {
                    opts.SkipStop = true;
                }
                else if (a.StartsWith("--install-dir=", StringComparison.OrdinalIgnoreCase))
                {
                    string val = a.Substring("--install-dir=".Length).Trim('"');
                    if (!string.IsNullOrWhiteSpace(val)) opts.InstallDir = val;
                }
            }
            return opts;
        }
    }

    internal static class InstallerCore
    {
        public static string DefaultInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "WFS LiveWallpaper");
        }

        public static string UserDataDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WFS-LiveWallpaper");
        }

        public static string StartMenuDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "WFS LiveWallpaper");
        }

        public static string DetectWebView2Version()
        {
            string[] roots =
            {
                @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
                @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
            };

            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                foreach (var path in roots)
                {
                    try
                    {
                        using (var k = hive.OpenSubKey(path))
                        {
                            var pv = k != null ? k.GetValue("pv") as string : null;
                            if (!string.IsNullOrWhiteSpace(pv) && pv != "0.0.0.0")
                            {
                                return pv;
                            }
                        }
                    }
                    catch { }
                }
            }
            return null;
        }

        public static bool HasEmbeddedPayload()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadResourceName) != null;
        }

        public static void PerformInstall(
            string installDir,
            bool createDesktopShortcut,
            bool enableStartup,
            bool launchAfterInstall,
            bool skipRegistry,
            bool skipStop,
            Action<int, string> progress)
        {
            if (string.IsNullOrWhiteSpace(installDir))
            {
                throw new InvalidOperationException("Please choose a valid installation folder.");
            }

            Action<int, string> report = (pct, msg) =>
            {
                if (progress != null) progress(pct, msg);
            };

            if (!skipStop)
            {
                report(8, "Closing any running WFS LiveWallpaper processes...");
                StopRunningApps(installDir);
            }

            report(20, "Preparing installation directory...");
            Directory.CreateDirectory(installDir);

            report(35, "Extracting native Rust engine & Glass Studio UI...");
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadResourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Embedded payload missing from Setup executable.");
                }

                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    int total = Math.Max(1, archive.Entries.Count);
                    int done = 0;
                    string fullRoot = Path.GetFullPath(installDir);
                    if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))
                        fullRoot += Path.DirectorySeparatorChar;

                    foreach (var entry in archive.Entries)
                    {
                        done++;
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            string dirTarget = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                            if (dirTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                            {
                                Directory.CreateDirectory(dirTarget);
                            }
                            continue;
                        }

                        string targetPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                        if (!targetPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                        using (var entryStream = entry.Open())
                        using (var outFile = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            entryStream.CopyTo(outFile);
                        }

                        int pct = 35 + (done * 40 / total);
                        report(pct, "Installing " + entry.Name + "...");
                    }
                }
            }

            report(80, "Copying uninstaller...");
            string selfExe = Assembly.GetExecutingAssembly().Location;
            string uninstallExe = Path.Combine(installDir, "WFS-LiveWallpaper-Uninstall.exe");
            if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe) &&
                !string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(uninstallExe), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExe, uninstallExe, true);
            }

            string studioExe = Path.Combine(installDir, "WfsStudio.exe");
            string engineExe = Path.Combine(installDir, "WFS-LiveWallpaper.exe");

            if (!skipRegistry)
            {
                report(86, "Creating Start Menu & Desktop shortcuts...");
                string startMenu = StartMenuDir();
                Directory.CreateDirectory(startMenu);
                CreateShortcut(
                    Path.Combine(startMenu, "WFS LiveWallpaper Studio.lnk"),
                    studioExe,
                    installDir,
                    "Open WFS LiveWallpaper Studio to browse, search, and manage wallpapers",
                    "");
                CreateShortcut(
                    Path.Combine(startMenu, "WFS LiveWallpaper Engine (Tray).lnk"),
                    engineExe,
                    installDir,
                    "Start lightweight WFS LiveWallpaper background engine",
                    "");
                CreateShortcut(
                    Path.Combine(startMenu, "Uninstall WFS LiveWallpaper.lnk"),
                    uninstallExe,
                    installDir,
                    "Uninstall WFS LiveWallpaper",
                    "--uninstall");

                if (createDesktopShortcut)
                {
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    CreateShortcut(
                        Path.Combine(desktop, "WFS LiveWallpaper Studio.lnk"),
                        studioExe,
                        installDir,
                        "Launch WFS LiveWallpaper Studio",
                        "");
                }

                report(92, "Registering Windows Apps & startup preferences...");
                UpdateStartupRegistry(enableStartup ? engineExe : null);
                RegisterAddRemovePrograms(installDir, studioExe, uninstallExe);
            }

            if (launchAfterInstall && File.Exists(studioExe))
            {
                report(97, "Launching WFS LiveWallpaper Studio...");
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = studioExe,
                        WorkingDirectory = installDir,
                        UseShellExecute = true
                    });
                }
                catch { }
            }

            report(100, "Installed successfully!");
        }

        public static void PerformUninstall(
            string installDir,
            bool removeUserData,
            bool skipRegistry,
            bool skipStop,
            Action<int, string> progress)
        {
            Action<int, string> report = (pct, msg) =>
            {
                if (progress != null) progress(pct, msg);
            };

            if (!skipStop)
            {
                report(15, "Stopping WFS LiveWallpaper processes...");
                StopRunningApps(installDir);
            }

            if (!skipRegistry)
            {
                report(40, "Removing startup & Windows App registration...");
                UpdateStartupRegistry(null);
                try { Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallRegKey, false); } catch { }

                report(55, "Removing Start Menu & Desktop shortcuts...");
                try
                {
                    string sm = StartMenuDir();
                    if (Directory.Exists(sm)) Directory.Delete(sm, true);
                }
                catch { }

                try
                {
                    string desktopLnk = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        "WFS LiveWallpaper Studio.lnk");
                    if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
                }
                catch { }
            }

            report(75, "Removing installed program files...");
            string selfExe = Path.GetFullPath(Assembly.GetExecutingAssembly().Location ?? "");
            bool selfInsideInstall = !string.IsNullOrEmpty(installDir) &&
                selfExe.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
            {
                foreach (var file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFullPath(file), selfExe, StringComparison.OrdinalIgnoreCase))
                        continue;
                    try { File.Delete(file); } catch { }
                }
                foreach (var dir in Directory.GetDirectories(installDir))
                {
                    try { Directory.Delete(dir, true); } catch { }
                }

                if (!selfInsideInstall)
                {
                    try { Directory.Delete(installDir, true); } catch { }
                }
                else
                {
                    ScheduleSelfFolderCleanup(installDir);
                }
            }

            if (removeUserData)
            {
                report(90, "Removing cached wallpapers & settings...");
                try
                {
                    string udir = UserDataDir();
                    if (Directory.Exists(udir)) Directory.Delete(udir, true);
                }
                catch { }
            }

            report(100, "WFS LiveWallpaper has been uninstalled.");
        }

        private static void StopRunningApps(string installDir)
        {
            foreach (var name in new[] { "WfsStudio", "WFS-LiveWallpaper" })
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(1200))
                            {
                                p.Kill();
                                p.WaitForExit(2000);
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            System.Threading.Thread.Sleep(250);
        }

        private static void UpdateStartupRegistry(string engineExePathOrNull)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Program.RunRegKey))
                {
                    if (key == null) return;
                    if (!string.IsNullOrEmpty(engineExePathOrNull))
                    {
                        key.SetValue(Program.RunRegValueName, "\"" + engineExePathOrNull + "\"");
                    }
                    else
                    {
                        key.DeleteValue(Program.RunRegValueName, false);
                    }
                }
            }
            catch { }
        }

        private static void RegisterAddRemovePrograms(string installDir, string iconExe, string uninstallExe)
        {
            long kb = 2048;
            try
            {
                long bytes = 0;
                foreach (var f in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    bytes += new FileInfo(f).Length;
                }
                kb = Math.Max(512, bytes / 1024);
            }
            catch { }

            using (var key = Registry.CurrentUser.CreateSubKey(Program.UninstallRegKey))
            {
                if (key == null) return;
                key.SetValue("DisplayName", Program.AppName);
                key.SetValue("DisplayVersion", Program.AppVersion);
                key.SetValue("Publisher", Program.PublisherName);
                key.SetValue("InstallLocation", installDir);
                key.SetValue("DisplayIcon", iconExe + ",0");
                key.SetValue("UninstallString", "\"" + uninstallExe + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + uninstallExe + "\" --uninstall --silent");
                key.SetValue("URLInfoAbout", Program.RepoUrl);
                key.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workDir, string description, string arguments)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                Marshal.FinalReleaseComObject(shortcut);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { }
        }

        private static void ScheduleSelfFolderCleanup(string installDir)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + installDir + "\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly CliOptions _opts;
        private readonly TextBox _dirBox = new TextBox();
        private readonly Button _browseBtn = new Button();
        private readonly CheckBox _chkDesktop = new CheckBox();
        private readonly CheckBox _chkStartup = new CheckBox();
        private readonly CheckBox _chkLaunch = new CheckBox();
        private readonly CheckBox _chkPurgeData = new CheckBox();
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly Label _statusLbl = new Label();
        private readonly Label _wv2Badge = new Label();
        private readonly Button _wv2Btn = new Button();
        private readonly Button _actionBtn = new Button();
        private readonly Button _cancelBtn = new Button();

        private bool _completed;
        private bool _busy;

        public SetupForm(CliOptions opts)
        {
            _opts = opts;
            Text = opts.Uninstall
                ? "Uninstall " + Program.AppName
                : Program.AppName + " Setup (v" + Program.AppVersion + ")";
            ClientSize = new Size(620, 480);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(11, 14, 23);
            ForeColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
        }

        private void BuildUi()
        {
            // Header Banner Panel
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            header.Paint += (s, e) =>
            {
                using (var br = new LinearGradientBrush(
                    header.ClientRectangle,
                    Color.FromArgb(14, 23, 42),
                    Color.FromArgb(16, 36, 48),
                    25f))
                {
                    e.Graphics.FillRectangle(br, header.ClientRectangle);
                }
                using (var pen = new Pen(Color.FromArgb(40, 0, 245, 212), 1))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };

            var logoBox = new Panel
            {
                BackColor = Color.Transparent,
                Bounds = new Rectangle(22, 22, 66, 66)
            };
            logoBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
                var rect = new RectangleF(3, 3, 60, 60);
                using (var gp = new GraphicsPath())
                {
                    float d = 26f;
                    gp.AddArc(rect.X, rect.Y, d, d, 180, 90);
                    gp.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                    gp.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                    gp.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                    gp.CloseFigure();
                    using (var bg = new LinearGradientBrush(rect, Color.FromArgb(11, 16, 29), Color.FromArgb(19, 29, 52), 45f))
                    using (var rim = new LinearGradientBrush(rect, Color.FromArgb(0, 245, 212), Color.FromArgb(168, 85, 247), 45f))
                    using (var penRim = new Pen(rim, 2.2f))
                    {
                        e.Graphics.FillPath(bg, gp);
                        e.Graphics.DrawPath(penRim, gp);
                    }
                }
                using (var wBrush = new LinearGradientBrush(new PointF(10, 20), new PointF(46, 46),
                    Color.FromArgb(0, 245, 212), Color.FromArgb(168, 85, 247)))
                using (var wPen = new Pen(wBrush, 5.2f))
                {
                    wPen.StartCap = LineCap.Round;
                    wPen.EndCap = LineCap.Round;
                    wPen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(wPen, new[]
                    {
                        new PointF(14, 23),
                        new PointF(21, 44),
                        new PointF(29, 30),
                        new PointF(36, 44),
                        new PointF(43, 23)
                    });
                }
                e.Graphics.FillPolygon(Brushes.White, new[]
                {
                    new PointF(47, 25),
                    new PointF(56, 33),
                    new PointF(47, 41)
                });
                e.Graphics.FillEllipse(new SolidBrush(Color.FromArgb(16, 185, 129)), 49, 10, 7, 7);
            };

            var titleLbl = new Label
            {
                Text = _opts.Uninstall ? "Uninstall WFS LiveWallpaper" : "WFS LiveWallpaper",
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(102, 23)
            };

            var subLbl = new Label
            {
                Text = _opts.Uninstall
                    ? "Removes shortcuts, background engine & registration cleanly."
                    : "Native 4K Desktop Motion  •  ~98 MB Rust Engine  •  0 MB Idle UI",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(104, 58)
            };

            header.Controls.Add(logoBox);
            header.Controls.Add(titleLbl);
            header.Controls.Add(subLbl);
            Controls.Add(header);

            int y = 130;

            if (!_opts.Uninstall)
            {
                // WebView2 check pill
                string wv2 = InstallerCore.DetectWebView2Version();
                _wv2Badge.Location = new Point(26, y);
                _wv2Badge.AutoSize = true;
                _wv2Badge.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                if (!string.IsNullOrEmpty(wv2))
                {
                    _wv2Badge.Text = "✓ Microsoft Edge WebView2 Runtime detected (v" + wv2 + ")";
                    _wv2Badge.ForeColor = Color.FromArgb(52, 211, 153);
                    Controls.Add(_wv2Badge);
                }
                else
                {
                    _wv2Badge.Text = "! Edge WebView2 Runtime not detected (required for Studio UI)";
                    _wv2Badge.ForeColor = Color.FromArgb(251, 191, 36);
                    _wv2Btn.Text = "Get WebView2 ↗";
                    _wv2Btn.Bounds = new Rectangle(456, y - 4, 138, 28);
                    StyleSecondaryButton(_wv2Btn);
                    _wv2Btn.Click += (s, e) => Process.Start(new ProcessStartInfo(Program.WebView2BootstrapUrl) { UseShellExecute = true });
                    Controls.Add(_wv2Badge);
                    Controls.Add(_wv2Btn);
                }
                y += 36;

                var locLbl = new Label
                {
                    Text = "Install folder (per-user — no Administrator password needed):",
                    ForeColor = Color.FromArgb(203, 213, 225),
                    AutoSize = true,
                    Location = new Point(26, y)
                };
                Controls.Add(locLbl);
                y += 24;

                _dirBox.Text = _opts.InstallDir;
                _dirBox.Bounds = new Rectangle(26, y, 476, 28);
                _dirBox.BackColor = Color.FromArgb(20, 25, 38);
                _dirBox.ForeColor = Color.White;
                _dirBox.BorderStyle = BorderStyle.FixedSingle;
                Controls.Add(_dirBox);

                _browseBtn.Text = "Browse...";
                _browseBtn.Bounds = new Rectangle(510, y - 1, 84, 28);
                StyleSecondaryButton(_browseBtn);
                _browseBtn.Click += (s, e) =>
                {
                    using (var fbd = new FolderBrowserDialog { SelectedPath = _dirBox.Text })
                    {
                        if (fbd.ShowDialog(this) == DialogResult.OK)
                        {
                            _dirBox.Text = Path.Combine(fbd.SelectedPath, "WFS LiveWallpaper");
                        }
                    }
                };
                Controls.Add(_browseBtn);
                y += 44;

                _chkDesktop.Text = "Create Desktop shortcut (WFS LiveWallpaper Studio)";
                _chkDesktop.Checked = _opts.CreateDesktopShortcut;
                _chkDesktop.AutoSize = true;
                _chkDesktop.Location = new Point(26, y);
                _chkDesktop.ForeColor = Color.FromArgb(226, 232, 240);
                Controls.Add(_chkDesktop);
                y += 28;

                _chkStartup.Text = "Start lightweight Rust wallpaper engine automatically on Windows login";
                _chkStartup.Checked = _opts.EnableStartup;
                _chkStartup.AutoSize = true;
                _chkStartup.Location = new Point(26, y);
                _chkStartup.ForeColor = Color.FromArgb(226, 232, 240);
                Controls.Add(_chkStartup);
                y += 28;

                _chkLaunch.Text = "Launch WFS LiveWallpaper Studio right after setup finishes";
                _chkLaunch.Checked = _opts.LaunchAfterInstall;
                _chkLaunch.AutoSize = true;
                _chkLaunch.Location = new Point(26, y);
                _chkLaunch.ForeColor = Color.FromArgb(226, 232, 240);
                Controls.Add(_chkLaunch);
                y += 42;
            }
            else
            {
                var infoLbl = new Label
                {
                    Text = "Install folder:\n" + _opts.InstallDir,
                    ForeColor = Color.FromArgb(203, 213, 225),
                    AutoSize = true,
                    Location = new Point(26, y)
                };
                Controls.Add(infoLbl);
                y += 56;

                _chkPurgeData.Text = "Also delete downloaded wallpapers, imported videos, and saved settings";
                _chkPurgeData.Checked = false;
                _chkPurgeData.AutoSize = true;
                _chkPurgeData.Location = new Point(26, y);
                _chkPurgeData.ForeColor = Color.FromArgb(226, 232, 240);
                Controls.Add(_chkPurgeData);
                y += 44;
            }

            _statusLbl.Text = _opts.Uninstall
                ? "Click Uninstall to remove WFS LiveWallpaper from this PC."
                : "Ready to install (~2 MB). Your wallpapers & settings stay safe across updates.";
            _statusLbl.ForeColor = Color.FromArgb(148, 163, 184);
            _statusLbl.Bounds = new Rectangle(26, 356, 568, 22);
            Controls.Add(_statusLbl);

            _progress.Bounds = new Rectangle(26, 384, 568, 18);
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            _progress.Value = 0;
            Controls.Add(_progress);

            _actionBtn.Text = _opts.Uninstall ? "Uninstall" : "Install WFS LiveWallpaper";
            _actionBtn.Bounds = new Rectangle(354, 418, 240, 40);
            _actionBtn.FlatStyle = FlatStyle.Flat;
            _actionBtn.FlatAppearance.BorderSize = 0;
            _actionBtn.BackColor = _opts.Uninstall ? Color.FromArgb(220, 38, 38) : Color.FromArgb(0, 245, 212);
            _actionBtn.ForeColor = _opts.Uninstall ? Color.White : Color.FromArgb(9, 13, 22);
            _actionBtn.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _actionBtn.Cursor = Cursors.Hand;
            _actionBtn.Click += async (s, e) => await OnActionClicked();
            Controls.Add(_actionBtn);

            _cancelBtn.Text = "Close";
            _cancelBtn.Bounds = new Rectangle(246, 418, 96, 40);
            StyleSecondaryButton(_cancelBtn);
            _cancelBtn.Click += (s, e) => Close();
            Controls.Add(_cancelBtn);
        }

        private static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            btn.BackColor = Color.FromArgb(30, 41, 59);
            btn.ForeColor = Color.FromArgb(226, 232, 240);
            btn.Cursor = Cursors.Hand;
        }

        private async Task OnActionClicked()
        {
            if (_completed)
            {
                Close();
                return;
            }
            if (_busy) return;
            _busy = true;
            _actionBtn.Enabled = false;
            _cancelBtn.Enabled = false;
            _dirBox.Enabled = false;
            _browseBtn.Enabled = false;

            string dir = _opts.Uninstall ? _opts.InstallDir : _dirBox.Text.Trim();
            bool desktop = _chkDesktop.Checked;
            bool startup = _chkStartup.Checked;
            bool launch = _chkLaunch.Checked;
            bool purge = _chkPurgeData.Checked;

            try
            {
                await Task.Run(() =>
                {
                    Action<int, string> uiReport = (pct, msg) =>
                    {
                        if (IsDisposed) return;
                        BeginInvoke((Action)(() =>
                        {
                            _progress.Value = Math.Max(0, Math.Min(100, pct));
                            _statusLbl.Text = msg;
                        }));
                    };

                    if (_opts.Uninstall)
                    {
                        InstallerCore.PerformUninstall(dir, purge, _opts.SkipRegistry, _opts.SkipStop, uiReport);
                    }
                    else
                    {
                        InstallerCore.PerformInstall(dir, desktop, startup, launch, _opts.SkipRegistry, _opts.SkipStop, uiReport);
                    }
                });

                _completed = true;
                _statusLbl.ForeColor = Color.FromArgb(52, 211, 153);
                _actionBtn.Text = "Finish";
                _actionBtn.BackColor = Color.FromArgb(16, 185, 129);
                _actionBtn.ForeColor = Color.FromArgb(9, 13, 22);
                _actionBtn.Enabled = true;
            }
            catch (Exception ex)
            {
                _statusLbl.ForeColor = Color.FromArgb(248, 113, 113);
                _statusLbl.Text = "Error: " + ex.Message;
                _actionBtn.Enabled = true;
                _cancelBtn.Enabled = true;
                _dirBox.Enabled = true;
                _browseBtn.Enabled = true;
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
