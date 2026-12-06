$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"

$engineExe = Join-Path $dist "WFS-LiveWallpaper.exe"
$studioExe = Join-Path $dist "WfsStudio.exe"

if (-not (Test-Path $studioExe)) {
    & (Join-Path $root "build.ps1")
}

if (Test-Path $engineExe) {
    Start-Process -FilePath $engineExe -WorkingDirectory $dist
    Start-Sleep -Milliseconds 400
} else {
    Write-Warning "WFS-LiveWallpaper.exe not built yet (Rust toolchain required). Launching WfsStudio.exe only."
}

Start-Process -FilePath $studioExe -WorkingDirectory $dist
