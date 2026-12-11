# Registers WinLock.scr as the current user's Windows Screensaver (no admin required)
# and optionally enables the WinLock Tray Daemon (Ctrl+Alt+L) at Windows startup.
param(
    [int]$IdleSeconds = 300,
    [switch]$EnableStartupTray,
    [switch]$RequireWindowsLockOnResume
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$DistDir = Join-Path $RepoRoot "dist"
$ScrPath = Join-Path $DistDir "WinLock.scr"
$ExePath = Join-Path $DistDir "WinLock.exe"

if (-not (Test-Path $ScrPath)) {
    Write-Host "WinLock.scr no existe todavía. Compilando primero..." -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot "build.ps1")
}

# Save install path pointer in LocalAppData
$AppDataDir = Join-Path $env:LOCALAPPDATA "WinLock"
New-Item -ItemType Directory -Force -Path $AppDataDir | Out-Null
Set-Content -Path (Join-Path $AppDataDir "install_path.txt") -Value $RepoRoot -Encoding UTF8

# Register Windows Screensaver for current user (HKCU)
$DesktopKey = "HKCU:\Control Panel\Desktop"
Set-ItemProperty -Path $DesktopKey -Name "SCRNSAVE.EXE" -Value $ScrPath
Set-ItemProperty -Path $DesktopKey -Name "ScreenSaveActive" -Value "1"
Set-ItemProperty -Path $DesktopKey -Name "ScreenSaveTimeOut" -Value ([string]$IdleSeconds)
Set-ItemProperty -Path $DesktopKey -Name "ScreenSaverIsSecure" -Value ($(if ($RequireWindowsLockOnResume) { "1" } else { "0" }))

# Notify Windows live session so the screensaver activates immediately without relogin
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class WinLockSpi {
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);
}
"@ -ErrorAction SilentlyContinue
[WinLockSpi]::SystemParametersInfo(0x0011, 1, [IntPtr]::Zero, 0x03) | Out-Null
[WinLockSpi]::SystemParametersInfo(0x000F, [uint32]$IdleSeconds, [IntPtr]::Zero, 0x03) | Out-Null

Write-Host "Salvapantallas de Windows configurado:" -ForegroundColor Green
Write-Host "  - Binario: $ScrPath"
Write-Host "  - Tiempo de inactividad: $IdleSeconds s"
Write-Host "  - Pedir inicio de sesión de Windows al volver: $($RequireWindowsLockOnResume.IsPresent)"

if ($EnableStartupTray) {
    $RunKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    Set-ItemProperty -Path $RunKey -Name "WinLockTray" -Value "`"$ExePath`" --tray"
    Write-Host "Inicio automático de la bandeja (Ctrl+Alt+L) activado." -ForegroundColor Green
}

Write-Host "`nListo. Puedes probarlo ejecutando: $ExePath" -ForegroundColor Cyan
