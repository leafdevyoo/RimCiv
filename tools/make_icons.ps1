param([string]$Out)
# Matches the game's main bar icons: 64x64, flat gray 187, about 46 px across, roughly a quarter to a third covered.
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

function New-Canvas {
    $bmp = New-Object System.Drawing.Bitmap 64, 64, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    return @($bmp, $g)
}

$gray = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 187, 187, 187))
$clear = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::Transparent)

function Draw-Person($g, $brush, [float]$cx, [float]$headTop, [float]$head, [float]$bodyTop, [float]$body, [float]$bottom) {
    $g.FillEllipse($brush, $cx - $head / 2, $headTop, $head, $head)
    $g.SetClip((New-Object System.Drawing.RectangleF 0, 0, 64, $bottom))
    $g.FillPie($brush, $cx - $body / 2, $bodyTop, $body, 2 * ($bottom - $bodyTop), 180, 180)
    $g.ResetClip()
}

# Census: a crowd of three, told apart by a gap instead of a second shade.
$c = New-Canvas; $bmp = $c[0]; $g = $c[1]
Draw-Person $g $gray 19 18 11 31 20 52
Draw-Person $g $gray 45 18 11 31 20 52
$g.CompositingMode = 'SourceCopy'
Draw-Person $g $clear 32 10 18 26 33 54
$g.CompositingMode = 'SourceOver'
Draw-Person $g $gray 32 12 14 28 28 52
$bmp.Save("$Out\Census.png", [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()

# Army: a shield with a sword cut out of it.
$c = New-Canvas; $bmp = $c[0]; $g = $c[1]
$shield = New-Object System.Drawing.Drawing2D.GraphicsPath
$shield.AddLine(12, 9, 52, 9)
$shield.AddBezier(52, 9, 53, 32, 44, 46, 32, 55)
$shield.AddBezier(32, 55, 20, 46, 11, 32, 12, 9)
$shield.CloseFigure()
$g.FillPath($gray, $shield)
$g.CompositingMode = 'SourceCopy'
$g.FillPolygon($clear, [System.Drawing.PointF[]]@(
    (New-Object System.Drawing.PointF 32, 13), (New-Object System.Drawing.PointF 36, 19),
    (New-Object System.Drawing.PointF 36, 36), (New-Object System.Drawing.PointF 28, 36),
    (New-Object System.Drawing.PointF 28, 19)))
$g.FillRectangle($clear, 22, 36, 20, 4)
$g.FillRectangle($clear, 29.5, 40, 5, 9)
$bmp.Save("$Out\Army.png", [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()

# Capital crown: drawn over a capital's map icon and tinted gold in game, so it is near-white with a dark rim.
$c = New-Canvas; $bmp = $c[0]; $g = $c[1]
$crown = New-Object System.Drawing.Drawing2D.GraphicsPath
$crown.AddPolygon([System.Drawing.PointF[]]@(
    (New-Object System.Drawing.PointF 8, 48), (New-Object System.Drawing.PointF 8, 18), (New-Object System.Drawing.PointF 21, 32),
    (New-Object System.Drawing.PointF 32, 12), (New-Object System.Drawing.PointF 43, 32), (New-Object System.Drawing.PointF 56, 18),
    (New-Object System.Drawing.PointF 56, 48)))
$rim = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 40, 30, 10)), 5
$rim.LineJoin = 'Round'
$g.DrawPath($rim, $crown)
$g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 240, 240, 240))), $crown)
$g.FillRectangle((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 40, 30, 10))), 8, 40, 48, 3)
$bmp.Save("$Out\Crown.png", [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
