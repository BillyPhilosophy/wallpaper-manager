$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$target = Join-Path $root 'Dependencies\webview2'
if (Test-Path (Join-Path $target 'lib\net462\Microsoft.Web.WebView2.Core.dll')) { return }
$version = '1.0.4370.26'
$package = Join-Path $root 'bin\webview2.nupkg'
$zip = Join-Path $root 'bin\webview2.zip'
New-Item -ItemType Directory -Force -Path (Join-Path $root 'bin') | Out-Null
if (-not (Test-Path $package)) {
  Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $package
}
Copy-Item $package $zip -Force
Expand-Archive -Path $zip -DestinationPath $target -Force
Remove-Item $zip -Force
