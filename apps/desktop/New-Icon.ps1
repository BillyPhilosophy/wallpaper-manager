$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assets = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'Assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null
function Add-RoundedRectangle($path, $rectangle, $radius) {
  $diameter = $radius * 2
  $path.AddArc($rectangle.X, $rectangle.Y, $diameter, $diameter, 180, 90)
  $path.AddArc($rectangle.Right - $diameter, $rectangle.Y, $diameter, $diameter, 270, 90)
  $path.AddArc($rectangle.Right - $diameter, $rectangle.Bottom - $diameter, $diameter, $diameter, 0, 90)
  $path.AddArc($rectangle.X, $rectangle.Bottom - $diameter, $diameter, $diameter, 90, 90)
  $path.CloseFigure()
}
function New-IconBitmap($size) {
  $bitmap = New-Object System.Drawing.Bitmap $size, $size
  $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
  $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $graphics.ScaleTransform($size / 256.0, $size / 256.0)
  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  Add-RoundedRectangle $path (New-Object System.Drawing.RectangleF 12, 12, 232, 232) 52
  $background = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF 256, 256), ([System.Drawing.ColorTranslator]::FromHtml('#172C48')), ([System.Drawing.ColorTranslator]::FromHtml('#090D15'))
  $graphics.FillPath($background, $path)
  $border = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(115, 75, 156, 255)), 2
  $graphics.DrawPath($border, $path)
  $shine = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 12), (New-Object System.Drawing.PointF 0, 130), ([System.Drawing.Color]::FromArgb(38, 255, 255, 255)), ([System.Drawing.Color]::FromArgb(0, 255, 255, 255))
  $graphics.FillPath($shine, $path)
  $wBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#EDF6FF'))
  $pen = New-Object System.Drawing.Pen $wBrush, 22
  $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
  $points = @(
    (New-Object System.Drawing.PointF 52, 76),
    (New-Object System.Drawing.PointF 82, 180),
    (New-Object System.Drawing.PointF 126, 111),
    (New-Object System.Drawing.PointF 166, 180),
    (New-Object System.Drawing.PointF 204, 66)
  )
  $graphics.DrawLines($pen, $points)
  $playBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#4B9CFF'))
  $graphics.FillPolygon($playBrush, @(
    (New-Object System.Drawing.PointF 118, 66),
    (New-Object System.Drawing.PointF 118, 103),
    (New-Object System.Drawing.PointF 147, 84.5)
  ))
  $graphics.Dispose()
  $path.Dispose(); $background.Dispose(); $border.Dispose(); $shine.Dispose(); $wBrush.Dispose(); $pen.Dispose(); $playBrush.Dispose()
  return $bitmap
}
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = @()
foreach ($size in $sizes) {
  $bitmap = New-IconBitmap $size
  $stream = New-Object System.IO.MemoryStream
  $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
  $images += ,@($size, $stream.ToArray())
  if ($size -eq 256) { $bitmap.Save((Join-Path $assets 'WallpaperAtelier.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
  $bitmap.Dispose(); $stream.Dispose()
}
$writer = New-Object System.IO.BinaryWriter([System.IO.File]::Create((Join-Path $assets 'WallpaperAtelier.ico')))
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
  $size = $image[0]; $bytes = $image[1]
  $writer.Write([byte]($(if ($size -eq 256) { 0 } else { $size })))
  $writer.Write([byte]($(if ($size -eq 256) { 0 } else { $size })))
  $writer.Write([byte]0); $writer.Write([byte]0)
  $writer.Write([uint16]1); $writer.Write([uint16]32)
  $writer.Write([uint32]$bytes.Length); $writer.Write([uint32]$offset)
  $offset += $bytes.Length
}
foreach ($image in $images) { $writer.Write($image[1]) }
$writer.Flush(); $writer.Close()
Write-Output "Created $assets\WallpaperAtelier.ico and WallpaperAtelier.png"
