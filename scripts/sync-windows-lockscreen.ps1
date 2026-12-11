# Sets the native Windows (Win+L) Lock Screen background image to match the active WinLock theme.
# Must run in Windows PowerShell 5.1 (powershell.exe) for built-in WinRT projection.
param(
    [string]$Theme = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ConfigPath = Join-Path $RepoRoot "config.json"

if (-not $Theme) {
    if (Test-Path $ConfigPath) {
        $cfg = Get-Content $ConfigPath -Raw | ConvertFrom-Json
        $Theme = $cfg.activeTheme
    }
    if (-not $Theme) { $Theme = "overgrown-window" }
}

$ThemeDir = Join-Path $RepoRoot "themes\$Theme"
$ManifestPath = Join-Path $ThemeDir "theme.json"
$ImagePath = Join-Path $ThemeDir "bg.jpg"

if (Test-Path $ManifestPath) {
    $manifest = Get-Content $ManifestPath -Raw | ConvertFrom-Json
    if ($manifest.background -and $manifest.background.type -eq "image" -and $manifest.background.file) {
        $ImagePath = Join-Path $ThemeDir $manifest.background.file
    }
}

if (-not (Test-Path $ImagePath)) {
    throw "No se encontró una imagen de fondo en $ImagePath (los fondos de vídeo no son compatibles con la pantalla de bloqueo nativa de Windows)."
}

# Load WinRT types in Windows PowerShell 5.1
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
})[0]

$asTaskAction = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction'
})[0]

[Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime] | Out-Null
[Windows.System.UserProfile.LockScreen, Windows.System.UserProfile, ContentType = WindowsRuntime] | Out-Null

$getFileOp = [Windows.Storage.StorageFile]::GetFileFromPathAsync($ImagePath)
$fileTask = $asTaskGeneric.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @($getFileOp))
$fileTask.Wait()
$storageFile = $fileTask.Result

$setOp = [Windows.System.UserProfile.LockScreen]::SetImageFileAsync($storageFile)
$setTask = $asTaskAction.Invoke($null, @($setOp))
$setTask.Wait()

Write-Host "Fondo de bloqueo nativo de Windows (Win+L) actualizado al tema '$Theme':" -ForegroundColor Green
Write-Host "  $ImagePath"
