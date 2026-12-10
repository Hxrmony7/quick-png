$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$outPath = Join-Path $assetsDir "itch-cover.png"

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

$W = 630
$H = 500
$bmp = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

# 1. Deep obsidian slate-blue background
$bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF(0, 0)),
    (New-Object System.Drawing.PointF($W, $H)),
    [System.Drawing.Color]::FromArgb(255, 14, 16, 24),
    [System.Drawing.Color]::FromArgb(255, 20, 26, 40))
$g.FillRectangle($bgBrush, 0, 0, $W, $H)

# Ambient cyan glow behind icon
$glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$glowPath.AddEllipse(155, 10, 320, 320)
$glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
$glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(62, 14, 165, 233)
$glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 14, 16, 24))
$g.FillPath($glowBrush, $glowPath)

# 2. Central App Icon Squircle (168x168)
$tileSize = 168.0
$tx = ($W - $tileSize) / 2.0
$ty = 56.0
$tileShadow = New-RoundedRect $tx ($ty + 10) $tileSize $tileSize 40
$shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(115, 0, 0, 0))
$g.FillPath($shadowBrush, $tileShadow)

$tilePath = New-RoundedRect $tx $ty $tileSize $tileSize 40
$tileBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF($tx, $ty)),
    (New-Object System.Drawing.PointF($tx, ($ty + $tileSize))),
    [System.Drawing.Color]::FromArgb(255, 30, 38, 52),
    [System.Drawing.Color]::FromArgb(255, 16, 18, 28))
$g.FillPath($tileBrush, $tilePath)
$rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 255, 255, 255), 1.6)
$g.DrawPath($rimPen, $tilePath)

# Cyan-blue rounded image frame inside icon
$fw = 94.0
$fh = 80.0
$fx = ($W - $fw) / 2.0
$fy = $ty + (($tileSize - $fh) / 2.0)
$framePath = New-RoundedRect $fx $fy $fw $fh 14
$frameGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF($fx, $fy)),
    (New-Object System.Drawing.PointF(($fx + $fw), ($fy + $fh))),
    [System.Drawing.Color]::FromArgb(255, 56, 189, 248),
    [System.Drawing.Color]::FromArgb(255, 59, 130, 246))
$framePen = New-Object System.Drawing.Pen($frameGrad, 10.5)
$g.DrawPath($framePen, $framePath)

$sunR = 8.5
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

# 3. Title & Subtitle
$sfCenter = New-Object System.Drawing.StringFormat
$sfCenter.Alignment = [System.Drawing.StringAlignment]::Center
$sfCenter.LineAlignment = [System.Drawing.StringAlignment]::Center

$titleFont = New-Object System.Drawing.Font("Segoe UI Semibold", 34, [System.Drawing.FontStyle]::Bold)
$titleBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 246, 246, 250))
$g.DrawString("QuickPNG", $titleFont, $titleBrush, (New-Object System.Drawing.RectangleF(0, 246, $W, 58)), $sfCenter)

$subFont = New-Object System.Drawing.Font("Segoe UI", 13.5)
$subBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 160, 168, 186))
$g.DrawString("Paste screenshots straight to PNG, JPG, or ICO on Windows", $subFont, $subBrush, (New-Object System.Drawing.RectangleF(36, 304, ($W - 72), 30)), $sfCenter)

# 4. Feature Pills Row
$pills = @("Ctrl+V -> PNG", "Drag Out File", "Crop & Resize", "Auto-Save Tray")
$pillFont = New-Object System.Drawing.Font("Segoe UI Semibold", 9.5)
$pillWidths = @()
$totalW = 0.0
foreach ($txt in $pills) {
    $sz = $g.MeasureString($txt, $pillFont)
    $pw = [Math]::Ceiling($sz.Width) + 22.0
    $pillWidths += $pw
    $totalW += $pw
}
$pillGap = 10.0
$totalW += $pillGap * ($pills.Count - 1)
$px = ($W - $totalW) / 2.0
$py = 360.0
$ph = 32.0

$pillBg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 26, 32, 46))
$pillBorder = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 52, 64, 88), 1.0)
$pillTxtBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 226, 232, 244))

for ($i = 0; $i -lt $pills.Count; $i++) {
    $pw = $pillWidths[$i]
    $pRect = New-Object System.Drawing.RectangleF($px, $py, $pw, $ph)
    $pPath = New-RoundedRect $px $py $pw $ph 16
    $g.FillPath($pillBg, $pPath)
    $g.DrawPath($pillBorder, $pPath)
    $g.DrawString($pills[$i], $pillFont, $pillTxtBrush, $pRect, $sfCenter)
    $pPath.Dispose()
    $px += $pw + $pillGap
}

# 5. Subtle format badges footer accent
$fmts = @("PNG", "JPG", "BMP", "ICO")
$fmtFont = New-Object System.Drawing.Font("Consolas", 9.5, [System.Drawing.FontStyle]::Bold)
$fw2 = 44.0
$fgap = 10.0
$ftotal = ($fmts.Count * $fw2) + (($fmts.Count - 1) * $fgap)
$fx2 = ($W - $ftotal) / 2.0
$fy2 = 424.0
for ($i = 0; $i -lt $fmts.Count; $i++) {
    $fr = New-Object System.Drawing.RectangleF($fx2, $fy2, $fw2, 22)
    $fp = New-RoundedRect $fx2 $fy2 $fw2 22 6
    $bgc = if ($i -eq 0) { [System.Drawing.Color]::FromArgb(255, 14, 165, 233) } else { [System.Drawing.Color]::FromArgb(255, 28, 34, 48) }
    $fgc = if ($i -eq 0) { [System.Drawing.Color]::White } else { [System.Drawing.Color]::FromArgb(255, 148, 163, 184) }
    $fb = New-Object System.Drawing.SolidBrush($bgc)
    $ftb = New-Object System.Drawing.SolidBrush($fgc)
    $g.FillPath($fb, $fp)
    $g.DrawString($fmts[$i], $fmtFont, $ftb, $fr, $sfCenter)
    $fb.Dispose(); $ftb.Dispose(); $fp.Dispose()
    $fx2 += $fw2 + $fgap
}

$bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()

$kb = [Math]::Round((Get-Item $outPath).Length / 1KB, 1)
Write-Host "Generated $outPath ($kb KB, ${W}x${H})" -ForegroundColor Green
