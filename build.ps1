param(
    [switch]$SkipRust,
    [switch]$Clippy,
    [switch]$SkipInstaller,
    [switch]$Offline
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$releaseDir = Join-Path $root "release"
$stage = Join-Path $env:TEMP ("wfs_stage_" + [Guid]::NewGuid().ToString("N"))

New-Item -ItemType Directory -Force -Path $dist | Out-Null
New-Item -ItemType Directory -Force -Path $stage | Out-Null

try {
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $csc)) {
        throw "csc.exe not found at $csc"
    }

    $wvPkg = Join-Path $root "vendor\webview2\pkg"
    $wvLib = Join-Path $wvPkg "lib\net462"
    $wvNative = Join-Path $wvPkg "runtimes\win-x64\native\WebView2Loader.dll"
    $wvCore = Join-Path $wvLib "Microsoft.Web.WebView2.Core.dll"
    $wvWinForms = Join-Path $wvLib "Microsoft.Web.WebView2.WinForms.dll"

    if (-not (Test-Path $wvCore) -or -not (Test-Path $wvWinForms) -or -not (Test-Path $wvNative)) {
        Write-Host "==> Fetching Microsoft.Web.WebView2 NuGet package into vendor\webview2..." -ForegroundColor Cyan
        $wvRoot = Join-Path $root "vendor\webview2"
        New-Item -ItemType Directory -Force -Path $wvRoot | Out-Null
        $nupkg = Join-Path $wvRoot "webview2.nupkg"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2" -OutFile $nupkg -UseBasicParsing
        if (Test-Path $wvPkg) { Remove-Item $wvPkg -Recurse -Force }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($nupkg, $wvPkg)
    }

    $brandIco = Join-Path $root "assets\wfs-brand.ico"
    $iconSwitch = @()
    if (Test-Path $brandIco) { $iconSwitch = @("-win32icon:$brandIco") }

    Write-Host "==> Building WfsStudio (WebView2 Manager UI)..." -ForegroundColor Cyan
    $stageStudioExe = Join-Path $stage "WfsStudio.exe"
    & $csc -nologo -platform:x64 -target:winexe -optimize+ `
        @iconSwitch `
        -out:$stageStudioExe `
        -reference:System.dll `
        -reference:System.Drawing.dll `
        -reference:System.Windows.Forms.dll `
        -reference:System.IO.Compression.dll `
        -reference:System.IO.Compression.FileSystem.dll `
        -reference:$wvCore `
        -reference:$wvWinForms `
        (Join-Path $root "src\Common\MiniJson.cs") `
        (Join-Path $root "src\Common\AppConfig.cs") `
        (Join-Path $root "src\Common\IpcProtocol.cs") `
        (Join-Path $root "src\WfsStudio\WallpaperFeedService.cs") `
        (Join-Path $root "src\WfsStudio\Program.cs")

    if ($LASTEXITCODE -ne 0) {
        throw "WfsStudio compilation failed."
    }

    Copy-Item -Force $wvCore $stage
    Copy-Item -Force $wvWinForms $stage
    Copy-Item -Force $wvNative $stage

    $stageUi = Join-Path $stage "ui"
    Copy-Item -Recurse -Force (Join-Path $root "src\WfsStudio\ui") $stageUi
    Write-Host "    Compiled fresh WfsStudio.exe" -ForegroundColor Green

    if (-not $SkipRust) {
        $cargoBin = Join-Path $env:USERPROFILE ".cargo\bin\cargo.exe"
        $rustupBin = Join-Path $env:USERPROFILE ".cargo\bin\rustup.exe"
        $cargoCmd = Get-Command cargo -ErrorAction SilentlyContinue
        if (-not (Test-Path $cargoBin) -and $null -ne $cargoCmd) { $cargoBin = $cargoCmd.Source }

        if (-not (Test-Path $cargoBin)) {
            Write-Warning "Rust/Cargo is not installed on this machine yet. Skipping native Rust engine binary build."
        } else {
            $env:Path = (Split-Path -Parent $cargoBin) + ";" + $env:Path
            $hasMsvc = $null -ne (Get-Command link.exe -ErrorAction SilentlyContinue) -or (Test-Path "C:\Program Files (x86)\Microsoft Visual Studio\2022")
            $prevToolchain = $env:RUSTUP_TOOLCHAIN
            if (-not $hasMsvc -and (Test-Path $rustupBin)) {
                $toolchains = & $rustupBin toolchain list 2>$null
                if ($toolchains -match "stable-x86_64-pc-windows-gnu") {
                    $env:RUSTUP_TOOLCHAIN = "stable-x86_64-pc-windows-gnu"
                    Write-Host "==> Using stable-x86_64-pc-windows-gnu toolchain (MSVC Build Tools not detected)..." -ForegroundColor DarkCyan
                }
            }

            Push-Location $root
            try {
                $cargoFlags = @()
                if ($Offline) { $cargoFlags += "--offline" }
                if ($Clippy) {
                    Write-Host "==> Running cargo clippy..." -ForegroundColor Cyan
                    & $cargoBin clippy --all-targets @cargoFlags
                    if ($LASTEXITCODE -ne 0) { throw "cargo clippy failed." }
                }
                Write-Host "==> Building Rust background engine (WFS-LiveWallpaper.exe)..." -ForegroundColor Cyan
                & $cargoBin build --release --bin WFS-LiveWallpaper @cargoFlags
                if ($LASTEXITCODE -ne 0) { throw "cargo build failed." }
                $stageEnginePath = Join-Path $stage "WFS-LiveWallpaper.exe"
                Copy-Item -Force (Join-Path $root "target\release\WFS-LiveWallpaper.exe") $stageEnginePath
                if (Test-Path $brandIco) {
                    try {
                        Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;

public static class PeIconStamper {
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr BeginUpdateResourceW(string pFileName, bool bDeleteExistingResources);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool UpdateResourceW(IntPtr hUpdate, IntPtr lpType, IntPtr lpName, ushort wLanguage, byte[] lpData, uint cbData);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EndUpdateResourceW(IntPtr hUpdate, bool fDiscard);

    public static void ApplyIco(string exePath, string icoPath) {
        byte[] ico = File.ReadAllBytes(icoPath);
        ushort count = BitConverter.ToUInt16(ico, 4);
        IntPtr hUpd = BeginUpdateResourceW(exePath, false);
        if (hUpd == IntPtr.Zero) return;
        bool ok = false;
        try {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms)) {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write(count);
                for (int i = 0; i < count; i++) {
                    int off = 6 + i * 16;
                    bw.Write(ico, off, 12);
                    bw.Write((ushort)(i + 1));
                    uint imgSize = BitConverter.ToUInt32(ico, off + 8);
                    uint imgOff = BitConverter.ToUInt32(ico, off + 12);
                    byte[] imgData = new byte[imgSize];
                    Buffer.BlockCopy(ico, (int)imgOff, imgData, 0, (int)imgSize);
                    if (!UpdateResourceW(hUpd, (IntPtr)3, (IntPtr)(i + 1), 0, imgData, imgSize)) return;
                }
                byte[] grp = ms.ToArray();
                if (!UpdateResourceW(hUpd, (IntPtr)14, (IntPtr)1, 0, grp, (uint)grp.Length)) return;
            }
            ok = true;
        } finally {
            EndUpdateResourceW(hUpd, !ok);
        }
    }
}
'@ -ErrorAction SilentlyContinue
                        [PeIconStamper]::ApplyIco($stageEnginePath, $brandIco)
                        Write-Host "    Embedded custom WFS icon into WFS-LiveWallpaper.exe" -ForegroundColor Green
                    } catch {
                        Write-Warning "PE icon stamp skipped: $($_.Exception.Message)"
                    }
                }
                Write-Host "    Compiled fresh WFS-LiveWallpaper.exe" -ForegroundColor Green
            } finally {
                $env:RUSTUP_TOOLCHAIN = $prevToolchain
                Pop-Location
            }
        }
    }

    # Sync staged files to dist/ cleanly, warning rather than failing if an already-running copy holds a lock
    foreach ($item in Get-ChildItem $stage) {
        $destPath = Join-Path $dist $item.Name
        try {
            if ($item.PSIsContainer) {
                if (Test-Path $destPath) { Remove-Item $destPath -Recurse -Force -ErrorAction Stop }
                Copy-Item -Recurse -Force $item.FullName $destPath -ErrorAction Stop
            } else {
                Copy-Item -Force $item.FullName $destPath -ErrorAction Stop
            }
        } catch {
            Write-Warning "Could not update '$destPath' because it is currently running; staged latest build cleanly in release\."
        }
    }

    if (-not $SkipInstaller) {
        $stageEngineExe = Join-Path $stage "WFS-LiveWallpaper.exe"
        if (-not (Test-Path $stageEngineExe)) {
            $fallbackEngine = Join-Path $dist "WFS-LiveWallpaper.exe"
            if (Test-Path $fallbackEngine) {
                Copy-Item -Force $fallbackEngine $stageEngineExe
            } else {
                throw "Cannot build installer: missing WFS-LiveWallpaper.exe"
            }
        }

        Write-Host "==> Packaging portable archive & standalone Setup installer..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

        $portableZip = Join-Path $releaseDir "WFS-LiveWallpaper-Portable.zip"
        if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::CreateFromDirectory(
            $stage,
            $portableZip,
            [System.IO.Compression.CompressionLevel]::Optimal,
            $false)

        $setupExe = Join-Path $releaseDir "WFS-LiveWallpaper-Setup.exe"
        if (Test-Path $setupExe) { Remove-Item $setupExe -Force }

        $resArg = "-resource:$portableZip,WfsPayload.zip"
        & $csc -nologo -platform:x64 -target:winexe -optimize+ `
            @iconSwitch `
            -out:$setupExe `
            -reference:System.dll `
            -reference:System.Drawing.dll `
            -reference:System.Windows.Forms.dll `
            -reference:System.IO.Compression.dll `
            -reference:System.IO.Compression.FileSystem.dll `
            $resArg `
            (Join-Path $root "src\WfsInstaller\Program.cs")

        if ($LASTEXITCODE -ne 0) {
            throw "Installer compilation failed."
        }

        Write-Host "    Built $portableZip ($([Math]::Round((Get-Item $portableZip).Length / 1KB)) KB)" -ForegroundColor Green
        Write-Host "    Built $setupExe ($([Math]::Round((Get-Item $setupExe).Length / 1KB)) KB)" -ForegroundColor Green
    }

    Write-Host "==> Build finished. Dist: $dist | Release: $releaseDir" -ForegroundColor Cyan
} finally {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
}
