param(
    [switch]$SkipRust,
    [switch]$Clippy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $dist | Out-Null

Write-Host "==> Building WfsStudio (WebView2 Manager UI)..." -ForegroundColor Cyan
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$wvLib = Join-Path $root "vendor\webview2\pkg\lib\net462"
$wvNative = Join-Path $root "vendor\webview2\pkg\runtimes\win-x64\native\WebView2Loader.dll"
$wvCore = Join-Path $wvLib "Microsoft.Web.WebView2.Core.dll"
$wvWinForms = Join-Path $wvLib "Microsoft.Web.WebView2.WinForms.dll"

if (-not (Test-Path $wvCore) -or -not (Test-Path $wvWinForms) -or -not (Test-Path $wvNative)) {
    throw "WebView2 SDK assemblies missing under vendor\webview2\pkg. Run NuGet fetch first."
}

$studioExe = Join-Path $dist "WfsStudio.exe"
& $csc -nologo -platform:x64 -target:winexe -optimize+ `
    -out:$studioExe `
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

Copy-Item -Force $wvCore $dist
Copy-Item -Force $wvWinForms $dist
Copy-Item -Force $wvNative $dist

$uiDest = Join-Path $dist "ui"
if (Test-Path $uiDest) { Remove-Item $uiDest -Recurse -Force }
Copy-Item -Recurse -Force (Join-Path $root "src\WfsStudio\ui") $uiDest

Write-Host "    Built $studioExe" -ForegroundColor Green

if (-not $SkipRust) {
    $cargoBin = Join-Path $env:USERPROFILE ".cargo\bin\cargo.exe"
    $rustupBin = Join-Path $env:USERPROFILE ".cargo\bin\rustup.exe"
    $cargoCmd = Get-Command cargo -ErrorAction SilentlyContinue
    if ($null -ne $cargoCmd) { $cargoBin = $cargoCmd.Source }

    if (-not (Test-Path $cargoBin)) {
        Write-Warning "Rust/Cargo is not installed on this machine yet. Skipping native Rust engine binary build."
    } else {
        $env:Path = (Split-Path -Parent $cargoBin) + ";" + $env:Path
        $hasMsvc = $null -ne (Get-Command link.exe -ErrorAction SilentlyContinue) -or (Test-Path "C:\Program Files (x86)\Microsoft Visual Studio\2022")
        $toolchainArg = @()
        if (-not $hasMsvc -and (Test-Path $rustupBin)) {
            $toolchains = & $rustupBin toolchain list 2>$null
            if ($toolchains -match "stable-x86_64-pc-windows-gnu") {
                $toolchainArg = @("+stable-x86_64-pc-windows-gnu")
                Write-Host "==> Using stable-x86_64-pc-windows-gnu toolchain (MSVC Build Tools not detected)..." -ForegroundColor DarkCyan
            }
        }

        Push-Location $root
        try {
            if ($Clippy) {
                Write-Host "==> Running cargo clippy..." -ForegroundColor Cyan
                & $cargoBin @toolchainArg clippy --all-targets
                if ($LASTEXITCODE -ne 0) { throw "cargo clippy failed." }
            }
            Write-Host "==> Building Rust background engine (WFS-LiveWallpaper.exe)..." -ForegroundColor Cyan
            & $cargoBin @toolchainArg build --release --bin WFS-LiveWallpaper
            if ($LASTEXITCODE -ne 0) { throw "cargo build failed." }
            Copy-Item -Force (Join-Path $root "target\release\WFS-LiveWallpaper.exe") (Join-Path $dist "WFS-LiveWallpaper.exe")
            Write-Host "    Built $(Join-Path $dist 'WFS-LiveWallpaper.exe')" -ForegroundColor Green
        } finally {
            Pop-Location
        }
    }
}

Write-Host "==> Build finished. Output directory: $dist" -ForegroundColor Cyan
