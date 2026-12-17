$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $compiler)) {
  $compiler = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $compiler)) {
  throw 'Windows .NET Framework C# compiler was not found.'
}
$output = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $output | Out-Null
& (Join-Path $root 'Restore-WebView2.ps1')
& corepack pnpm --dir (Join-Path $root '..\..') --filter @wallpaper-manager/web build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$runtime = Join-Path $output 'Runtime'
if (Test-Path $runtime) { Remove-Item $runtime -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $runtime 'assets') | Out-Null
Copy-Item (Join-Path $root '..\web\dist\preview.html') $runtime -Force
Copy-Item (Join-Path $root '..\web\dist\assets\preview-*') (Join-Path $runtime 'assets') -Force
Copy-Item (Join-Path $root '..\web\dist\assets\modulepreload-*') (Join-Path $runtime 'assets') -Force
$sources = @('App.cs', 'AppIcon.cs', 'ApiClient.cs', 'AuthenticatedMediaProxy.cs', 'DesktopInputForwarder.cs', 'LoginWindow.cs', 'MainWindow.cs', 'NativeDesktop.cs', 'OfflineLibrary.cs', 'PackageCache.cs', 'RuntimeLog.cs', 'UiTheme.cs', 'VideoCache.cs', 'VideoWallpaperWindow.cs') | ForEach-Object { Join-Path $root $_ }
$framework = Split-Path -Parent $compiler
$wpf = Join-Path $framework 'WPF'
$webview = Join-Path $root 'Dependencies\webview2\lib\net462'
$references = @(
  (Join-Path $framework 'System.dll'),
  (Join-Path $framework 'System.Core.dll'),
  (Join-Path $framework 'System.Drawing.dll'),
  (Join-Path $framework 'System.Windows.Forms.dll'),
  (Join-Path $framework 'System.Net.Http.dll'),
  (Join-Path $framework 'System.Runtime.Serialization.dll'),
  (Join-Path $framework 'System.Web.dll'),
  (Join-Path $framework 'System.Xaml.dll'),
  (Join-Path $wpf 'WindowsBase.dll'),
  (Join-Path $wpf 'PresentationCore.dll'),
  (Join-Path $wpf 'PresentationFramework.dll'),
  (Join-Path $webview 'Microsoft.Web.WebView2.Core.dll'),
  (Join-Path $webview 'Microsoft.Web.WebView2.Wpf.dll'),
  (Join-Path $webview 'Microsoft.Web.WebView2.WinForms.dll')
) | ForEach-Object { "/reference:$_" }
$icon = Join-Path $root 'Assets\WallpaperAtelier.ico'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 "/win32icon:$icon" "/out:$(Join-Path $output 'WallpaperManagerDesktop.exe')" $references $sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item (Join-Path $webview 'Microsoft.Web.WebView2.Core.dll') $output -Force
Copy-Item (Join-Path $webview 'Microsoft.Web.WebView2.Wpf.dll') $output -Force
Copy-Item (Join-Path $webview 'Microsoft.Web.WebView2.WinForms.dll') $output -Force
Copy-Item (Join-Path $root 'Dependencies\webview2\runtimes\win-x64\native\WebView2Loader.dll') $output -Force
Write-Output "Build complete: $(Join-Path $output 'WallpaperManagerDesktop.exe')"
