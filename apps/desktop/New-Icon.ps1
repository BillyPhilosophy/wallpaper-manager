# Source of truth: Assets\WallpaperAtelier.svg
# Rasterizes the SVG with the repo's Playwright Chromium and rebuilds the PNG / multi-size ICO.
$ErrorActionPreference = 'Stop'
node (Join-Path $PSScriptRoot 'New-Icon.mjs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
