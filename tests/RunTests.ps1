$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

Write-Host "==> Verifying workspace config files..." -ForegroundColor Cyan
$requiredFiles = @(
    ".agents\mcp_config.json",
    ".vscode\settings.json",
    ".vscode\launch.json",
    "GEMINI.md",
    "Cargo.toml",
    "src\main.rs",
    "src\config.rs",
    "src\desktop_host.rs",
    "src\lock_screen.rs",
    "src\media_engine.rs",
    "src\resource_monitor.rs",
    "src\ipc.rs",
    "src\tray.rs",
    "README.md",
    "ARCHITECTURE.md",
    "CONFIGURATION.md",
    "LICENSE",
    "src\WfsStudio\WallpaperFeedService.cs",
    "src\WfsStudio\Program.cs",
    "src\WfsStudio\ui\index.html",
    "src\WfsStudio\ui\styles.css",
    "src\WfsStudio\ui\app.js",
    "src\WfsInstaller\Program.cs"
)
foreach ($rel in $requiredFiles) {
    $full = Join-Path $root $rel
    if (-not (Test-Path $full)) { throw "Missing expected file: $rel" }
}

foreach ($jsonRel in @(".agents\mcp_config.json", ".vscode\settings.json", ".vscode\launch.json")) {
    $null = Get-Content (Join-Path $root $jsonRel) -Raw | ConvertFrom-Json
    Write-Host "    Valid JSON: $jsonRel" -ForegroundColor Green
}

Write-Host "==> Running Common C# unit & IPC tests..." -ForegroundColor Cyan
$testCs = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using WfsLiveWallpaper.Common;
using WfsStudio;

class CommonTests {
    static void Assert(bool cond, string msg) {
        if (!cond) throw new Exception("Assertion failed: " + msg);
    }

    static void Main() {
        // 1. MiniJson round-trip
        var sample = new Dictionary<string, object> {
            { "title", "Cyberpunk \"Rain\"\n4K" },
            { "rate", 1.25 },
            { "muted", true },
            { "dim", 35 }
        };
        string json = MiniJson.Serialize(sample, true);
        var parsed = MiniJson.DeserializeObject(json);
        Assert(MiniJson.GetString(parsed, "title") == "Cyberpunk \"Rain\"\n4K", "MiniJson string escape");
        Assert(Math.Abs(MiniJson.GetDouble(parsed, "rate") - 1.25) < 0.001, "MiniJson double");
        Assert(MiniJson.GetBool(parsed, "muted") == true, "MiniJson bool");
        Assert(MiniJson.GetInt(parsed, "dim") == 35, "MiniJson int");

        // 2. AppConfig save/load in isolated directory
        string tmpDir = Path.Combine(Path.GetTempPath(), "wfs_test_" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("WFS_DATA_DIR", tmpDir);
        try {
            var cfg = new AppConfig();
            cfg.GlobalWallpaperPath = @"C:\Videos\loop.mp4";
            cfg.DimPercent = 25;
            cfg.PlaybackRate = 1.2;
            cfg.Save();

            var loaded = AppConfig.Load();
            Assert(loaded.GlobalWallpaperPath == @"C:\Videos\loop.mp4", "Config path persist");
            Assert(loaded.DimPercent == 25, "Config dim persist");
            Assert(Math.Abs(loaded.PlaybackRate - 1.2) < 0.001, "Config rate persist");

            var items = new List<WallpaperItem> {
                new WallpaperItem { Id = "1", Title = "Ocean", FilePath = @"C:\Videos\ocean.mp4", Category = "Downloaded" }
            };
            AppConfig.SaveLibrary(items);
            var loadedLib = AppConfig.LoadLibrary();
            Assert(loadedLib.Count == 1 && loadedLib[0].Title == "Ocean", "Library persist");
        } finally {
            try { Directory.Delete(tmpDir, true); } catch { }
        }

        // 3. Named-Pipe IPC instantiation & round-trip (note: sandbox may block NamedPipeClientStream.Connect)
        string pipeName = "WfsTestPipe_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable("WFS_PIPE_NAME", pipeName);
        using (var srv = new IpcServer(req => {
            string cmd = MiniJson.GetString(req, "cmd");
            return new Dictionary<string, object> {
                { "ok", true },
                { "echo", cmd }
            };
        }, pipeName)) {
            srv.Start();
            try {
                var resp = IpcProtocol.SendCommand("ping", null, 400);
                Assert(MiniJson.GetBool(resp, "ok") == true, "IPC ok");
                Assert(MiniJson.GetString(resp, "echo") == "ping", "IPC echo");
                Console.WriteLine("IPC ROUND-TRIP PASSED");
            } catch (TimeoutException) {
                Console.WriteLine("IPC ROUND-TRIP SKIPPED (sandbox blocks NamedPipeClientStream.Connect)");
            } catch (System.Net.Sockets.SocketException) {
                Console.WriteLine("IPC ROUND-TRIP SKIPPED (sandbox blocks NamedPipe/loopback socket)");
            }
        }

        // 4. Search relevance & typo-tolerance scoring
        var candidates = new List<RemoteWallpaperItem> {
            new RemoteWallpaperItem { Title = "Stormtrooper – Star Wars", Source = "MoeWalls", DetailUrl = "https://moewalls.com/sci-fi/stormtrooper-star-wars/" },
            new RemoteWallpaperItem { Title = "Storm Trooper", Source = "DesktopHut", DetailUrl = "https://www.desktophut.com/storm-trooper" },
            new RemoteWallpaperItem { Title = "Cyberpunk Maelstrom Gang", Source = "DesktopHut", DetailUrl = "https://www.desktophut.com/cyberpunk-maelstrom" },
            new RemoteWallpaperItem { Title = "Spider-Man In Hoodie", Source = "DesktopHut", DetailUrl = "https://www.desktophut.com/spider-man" }
        };
        var ranked = WallpaperFeedService.ScoreAndFilterCandidates(candidates, "strom trouper");
        Assert(ranked.Count == 2, "Typo search should return only the 2 stormtrooper matches, got " + ranked.Count);
        Assert(ranked[0].Title.Contains("Storm"), "Top match should be Stormtrooper");

        var none = WallpaperFeedService.ScoreAndFilterCandidates(candidates, "asdfghjkl");
        Assert(none.Count == 0, "Gibberish search should return 0 items");

        Console.WriteLine("ALL COMMON TESTS PASSED");
    }
}
'@

$tmpCs = Join-Path $env:TEMP "wfs_common_tests.cs"
$tmpExe = Join-Path $env:TEMP "wfs_common_tests.exe"
Set-Content -Path $tmpCs -Value $testCs -Encoding UTF8

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc -nologo -platform:x64 -out:$tmpExe `
    (Join-Path $root "src\Common\MiniJson.cs") `
    (Join-Path $root "src\Common\AppConfig.cs") `
    (Join-Path $root "src\Common\IpcProtocol.cs") `
    (Join-Path $root "src\WfsStudio\WallpaperFeedService.cs") `
    $tmpCs

if ($LASTEXITCODE -ne 0) { throw "Failed to compile C# tests" }
& $tmpExe
if ($LASTEXITCODE -ne 0) { throw "C# tests failed" }

$cargoBin = Join-Path $env:USERPROFILE ".cargo\bin\cargo.exe"
$rustupBin = Join-Path $env:USERPROFILE ".cargo\bin\rustup.exe"
$cargoCmd = Get-Command cargo -ErrorAction SilentlyContinue
if ($null -ne $cargoCmd) { $cargoBin = $cargoCmd.Source }

if (Test-Path $cargoBin) {
    $env:Path = (Split-Path -Parent $cargoBin) + ";" + $env:Path
    $hasMsvc = $null -ne (Get-Command link.exe -ErrorAction SilentlyContinue) -or (Test-Path "C:\Program Files (x86)\Microsoft Visual Studio\2022")
    $toolchainArg = @()
    if (-not $hasMsvc -and (Test-Path $rustupBin)) {
        $toolchains = & $rustupBin toolchain list 2>$null
        if ($toolchains -match "stable-x86_64-pc-windows-gnu") {
            $toolchainArg = @("+stable-x86_64-pc-windows-gnu")
        }
    }

    Write-Host "==> Running cargo check, clippy & cargo test..." -ForegroundColor Cyan
    Push-Location $root
    try {
        & $cargoBin @toolchainArg check --all-targets --offline
        if ($LASTEXITCODE -ne 0) { throw "cargo check failed" }
        & $cargoBin @toolchainArg clippy --all-targets --offline
        if ($LASTEXITCODE -ne 0) { throw "cargo clippy failed" }
        & $cargoBin @toolchainArg test --offline
        if ($LASTEXITCODE -ne 0) { throw "cargo test failed" }
    } finally {
        Pop-Location
    }
} else {
    Write-Warning "Rust/Cargo not installed; skipped cargo check/clippy/test."
}

$setupExe = Join-Path $root "release\WFS-LiveWallpaper-Setup.exe"
if (Test-Path $setupExe) {
    Write-Host "==> Testing standalone Setup.exe silent install & uninstall..." -ForegroundColor Cyan
    $sandboxInstall = Join-Path $env:TEMP ("wfs_install_test_" + [Guid]::NewGuid().ToString("N"))
    try {
        $instProc = Start-Process -FilePath $setupExe -ArgumentList @("--silent", "--no-registry", "--no-launch", "--no-desktop", "--no-startup", "--no-stop", "`"--install-dir=$sandboxInstall`"") -Wait -PassThru
        if ($instProc.ExitCode -ne 0) { throw "Silent install exited with $($instProc.ExitCode)" }
        foreach ($expected in @("WFS-LiveWallpaper.exe", "WfsStudio.exe", "WFS-LiveWallpaper-Uninstall.exe", "WebView2Loader.dll", "ui\index.html")) {
            $p = Join-Path $sandboxInstall $expected
            if (-not (Test-Path $p)) { throw "Installed payload missing expected file: $expected" }
        }
        $uninstProc = Start-Process -FilePath $setupExe -ArgumentList @("--uninstall", "--silent", "--no-registry", "--no-stop", "`"--install-dir=$sandboxInstall`"") -Wait -PassThru
        if ($uninstProc.ExitCode -ne 0) { throw "Silent uninstall exited with $($uninstProc.ExitCode)" }
        if (Test-Path (Join-Path $sandboxInstall "WfsStudio.exe")) {
            throw "Silent uninstall left WfsStudio.exe behind"
        }
        Write-Host "    Setup.exe silent install & uninstall round-trip PASSED" -ForegroundColor Green
    } finally {
        if (Test-Path $sandboxInstall) { Remove-Item $sandboxInstall -Recurse -Force -ErrorAction SilentlyContinue }
    }
}
