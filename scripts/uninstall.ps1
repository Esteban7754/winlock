# Removes WinLock from Windows Screensaver and Startup registry keys
$ErrorActionPreference = "Stop"

$DesktopKey = "HKCU:\Control Panel\Desktop"
$RunKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"

$currentScr = (Get-ItemProperty -Path $DesktopKey -Name "SCRNSAVE.EXE" -ErrorAction SilentlyContinue).'SCRNSAVE.EXE'
if ($currentScr -and $currentScr -like "*WinLock.scr*") {
    Remove-ItemProperty -Path $DesktopKey -Name "SCRNSAVE.EXE" -ErrorAction SilentlyContinue
    Set-ItemProperty -Path $DesktopKey -Name "ScreenSaveActive" -Value "0"
    Write-Host "Salvapantallas WinLock desregistrado." -ForegroundColor Yellow
}

if (Get-ItemProperty -Path $RunKey -Name "WinLockTray" -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $RunKey -Name "WinLockTray" -ErrorAction SilentlyContinue
    Write-Host "Inicio automático de WinLockTray eliminado." -ForegroundColor Yellow
}

Write-Host "Desinstalación completada." -ForegroundColor Green
