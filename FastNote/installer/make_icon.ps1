Add-Type -AssemblyName System.Drawing

$assets = 'C:\Users\Wjy\Desktop\fastnote\FastNote\Assets'
$pngPath = Join-Path $assets 'FastNote.png'
$icoPath = Join-Path $assets 'FastNote.ico'

$size = 256
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::FromArgb(0xF3,0xF7,0xFC))

$rect = New-Object System.Drawing.Rectangle 28, 24, 176, 208
$shadow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(35, 28, 57, 94))
$g.FillRectangle($shadow, 38, 34, 176, 208)

$pageBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$g.FillRectangle($pageBrush, $rect)
$borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(44, 94, 156), 8)
$g.DrawRectangle($borderPen, $rect)

$bluePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(107, 150, 201), 6)
foreach ($y in 74, 106, 138, 170) { $g.DrawLine($bluePen, 52, $y, 178, $y) }

$accentPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(219, 89, 66), 10)
$g.DrawLine($accentPen, 68, 46, 68, 212)

$penBodyBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(28, 86, 143))
$penTipBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(232, 181, 87))
$g.TranslateTransform(168, 162)
$g.RotateTransform(-28)
$g.FillRectangle($penBodyBrush, -10, -52, 22, 92)
$tipPoints = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point(-10, 40)),
    (New-Object System.Drawing.Point(12, 40)),
    (New-Object System.Drawing.Point(1, 72))
)
$g.FillPolygon($penTipBrush, $tipPoints)
$g.ResetTransform()

$g.DrawEllipse((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(65, 145, 101), 8)), 148, 42, 58, 58)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(65, 145, 101))), 168, 62, 18, 18)

$bmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()

[byte[]]$pngBytes = [System.IO.File]::ReadAllBytes($pngPath)
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]1)
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]32)
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)
$bw.Write($pngBytes)
$bw.Flush()
$bw.Close()
