# Compiles WinLock.exe and WinLock.scr using Windows' built-in C# compiler (zero .NET SDK required)
$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcFile = Join-Path $RepoRoot "src\Program.cs"
$LibDir = Join-Path $RepoRoot "lib"
$DistDir = Join-Path $RepoRoot "dist"
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $Csc)) {
    throw "No se encontró csc.exe en $Csc."
}

# Fetch WebView2 binaries if not present
& (Join-Path $PSScriptRoot "fetch-webview2.ps1")

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

$OutExe = Join-Path $DistDir "WinLock.exe"
$OutScr = Join-Path $DistDir "WinLock.scr"
$CoreDll = Join-Path $LibDir "Microsoft.Web.WebView2.Core.dll"
$WinFormsDll = Join-Path $LibDir "Microsoft.Web.WebView2.WinForms.dll"
$LoaderDll = Join-Path $LibDir "WebView2Loader.dll"

Write-Host "Compilando WinLock (x64, WebView2 nativo)..." -ForegroundColor Cyan

& $Csc `
    /nologo `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    /out:$OutExe `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Web.Extensions.dll `
    /r:$CoreDll `
    /r:$WinFormsDll `
    $SrcFile

if ($LASTEXITCODE -ne 0) {
    throw "Error de compilación (código $LASTEXITCODE)."
}

# Copy runtime DLLs & create .scr screensaver twin
Copy-Item $CoreDll $DistDir -Force
Copy-Item $WinFormsDll $DistDir -Force
Copy-Item $LoaderDll $DistDir -Force
Copy-Item $OutExe $OutScr -Force

$exeSize = [Math]::Round((Get-Item $OutExe).Length / 1KB, 1)
Write-Host "Compilación completada:" -ForegroundColor Green
Write-Host "  - $OutExe ($exeSize KB)"
Write-Host "  - $OutScr (Windows Screensaver)"
