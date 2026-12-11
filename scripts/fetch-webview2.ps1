# Downloads Microsoft.Web.WebView2 NuGet package and extracts the minimal .NET 4.6.2 + win-x64 DLLs
param(
    [string]$Version = "1.0.2792.45"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$LibDir = Join-Path $RepoRoot "lib"
New-Item -ItemType Directory -Force -Path $LibDir | Out-Null

$CoreDll = Join-Path $LibDir "Microsoft.Web.WebView2.Core.dll"
$WinFormsDll = Join-Path $LibDir "Microsoft.Web.WebView2.WinForms.dll"
$LoaderDll = Join-Path $LibDir "WebView2Loader.dll"

if ((Test-Path $CoreDll) -and (Test-Path $WinFormsDll) -and (Test-Path $LoaderDll)) {
    Write-Host "WebView2 binaries already present in $LibDir" -ForegroundColor Green
    exit 0
}

$PkgUrl = "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$Version"
$ZipPath = Join-Path $LibDir "webview2.zip"
$ExtractDir = Join-Path $LibDir "webview2_pkg"

Write-Host "Downloading Microsoft.Web.WebView2 $Version from NuGet..." -ForegroundColor Cyan
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Invoke-WebRequest -Uri $PkgUrl -OutFile $ZipPath -UseBasicParsing

if (Test-Path $ExtractDir) { Remove-Item -Recurse -Force $ExtractDir }
Expand-Archive -Path $ZipPath -DestinationPath $ExtractDir -Force

Copy-Item (Join-Path $ExtractDir "lib\net462\Microsoft.Web.WebView2.Core.dll") $CoreDll -Force
Copy-Item (Join-Path $ExtractDir "lib\net462\Microsoft.Web.WebView2.WinForms.dll") $WinFormsDll -Force
Copy-Item (Join-Path $ExtractDir "runtimes\win-x64\native\WebView2Loader.dll") $LoaderDll -Force

Remove-Item -Force $ZipPath
Remove-Item -Recurse -Force $ExtractDir

Write-Host "Extracted WebView2 DLLs to $LibDir" -ForegroundColor Green
