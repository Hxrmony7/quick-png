$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$icoPath = Join-Path $assetsDir "app.ico"

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = $r * 2.0
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Render-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $margin = $s * 0.055
    $tile = $s - ($margin * 2.0)
    $radius = $tile * 0.25

    $tilePath = New-RoundedRect $margin $margin $tile $tile $radius
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF($margin, $margin)),
        (New-Object System.Drawing.PointF($margin, ($margin + $tile))),
        [System.Drawing.Color]::FromArgb(255, 28, 36, 48),
        [System.Drawing.Color]::FromArgb(255, 16, 18, 26))
    $g.FillPath($bgBrush, $tilePath)

    $rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 255, 255, 255), [Math]::Max(1.0, $s * 0.015))
    $g.DrawPath($rimPen, $tilePath)

    # Crisp cyan-blue rounded image frame
    $fw = $s * 0.56
    $fh = $s * 0.48
    $fx = ($s - $fw) / 2.0
    $fy = ($s - $fh) / 2.0
    $framePath = New-RoundedRect $fx $fy $fw $fh ($s * 0.08)

    $frameGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF($fx, $fy)),
        (New-Object System.Drawing.PointF(($fx + $fw), ($fy + $fh))),
        [System.Drawing.Color]::FromArgb(255, 56, 189, 248),
        [System.Drawing.Color]::FromArgb(255, 59, 130, 246))
    $framePen = New-Object System.Drawing.Pen($frameGrad, [Math]::Max(1.5, $s * 0.065))
    $g.DrawPath($framePen, $framePath)

    # Sun dot + mountain silhouette inside frame
    $sunR = $s * 0.05
    $sunBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 189, 248))
    $g.FillEllipse($sunBrush, ($fx + $fw * 0.24 - $sunR), ($fy + $fh * 0.30 - $sunR), ($sunR * 2.0), ($sunR * 2.0))

    $mtnPts = @(
        (New-Object System.Drawing.PointF(($fx + $fw * 0.14), ($fy + $fh * 0.80))),
        (New-Object System.Drawing.PointF(($fx + $fw * 0.42), ($fy + $fh * 0.46))),
        (New-Object System.Drawing.PointF(($fx + $fw * 0.62), ($fy + $fh * 0.66))),
        (New-Object System.Drawing.PointF(($fx + $fw * 0.76), ($fy + $fh * 0.52))),
        (New-Object System.Drawing.PointF(($fx + $fw * 0.88), ($fy + $fh * 0.80)))
    )
    $mtnBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 244, 248, 255))
    $g.FillPolygon($mtnBrush, $mtnPts)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $mtnBrush.Dispose()
    $sunBrush.Dispose()
    $framePen.Dispose()
    $frameGrad.Dispose()
    $framePath.Dispose()
    $rimPen.Dispose()
    $bgBrush.Dispose()
    $tilePath.Dispose()
    $g.Dispose()
    $bmp.Dispose()
    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 256)
$pngList = @()
foreach ($sz in $sizes) { $pngList += ,@($sz, (Render-IconPng $sz)) }

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$pngList.Count)

$offset = 6 + (16 * $pngList.Count)
foreach ($entry in $pngList) {
    $sz = [int]$entry[0]
    $data = [byte[]]$entry[1]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte); $bw.Write($dimByte); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length); $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($entry in $pngList) { $bw.Write([byte[]]$entry[1]) }
$bw.Flush(); $bw.Dispose(); $fs.Dispose()

$kb = [Math]::Round((Get-Item $icoPath).Length / 1KB, 1)
Write-Host "Generated $icoPath ($kb KB)" -ForegroundColor Green
