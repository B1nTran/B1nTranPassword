$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$icoPath = Join-Path $assetsDir "app.ico"

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.05
    $box = $s - ($pad * 2)
    $radius = $s * 0.22

    # Jet black rounded square background with crisp white border
    $bgPath = New-RoundedRectPath $pad $pad $box $box $radius
    $blackBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 10, 10, 10))
    $g.FillPath($blackBrush, $bgPath)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 255, 255), [Math]::Max(1.0, $s * 0.045))
    $g.DrawPath($borderPen, $bgPath)

    # White padlock shackle (top arch)
    $shackleW = $s * 0.34
    $shackleH = $s * 0.32
    $shackleX = ($s - $shackleW) / 2.0
    $shackleY = $s * 0.19
    $shacklePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, [Math]::Max(1.8, $s * 0.085))
    $shacklePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $shacklePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($shacklePen, $shackleX, $shackleY, $shackleW, $shackleH, 180, 180)
    $g.DrawLine($shacklePen, $shackleX, $shackleY + ($shackleH / 2.0), $shackleX, $s * 0.48)
    $g.DrawLine($shacklePen, $shackleX + $shackleW, $shackleY + ($shackleH / 2.0), $shackleX + $shackleW, $s * 0.48)

    # White padlock body
    $bodyW = $s * 0.54
    $bodyH = $s * 0.36
    $bodyX = ($s - $bodyW) / 2.0
    $bodyY = $s * 0.45
    $bodyPath = New-RoundedRectPath $bodyX $bodyY $bodyW $bodyH ($s * 0.08)
    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillPath($whiteBrush, $bodyPath)

    # Black keyhole inside padlock body
    $dotR = $s * 0.065
    $cx = $s / 2.0
    $cy = $bodyY + ($bodyH * 0.42)
    $g.FillEllipse($blackBrush, $cx - $dotR, $cy - $dotR, $dotR * 2, $dotR * 2)
    $stemW = $s * 0.055
    $stemH = $bodyH * 0.32
    $g.FillRectangle($blackBrush, $cx - ($stemW / 2.0), $cy, $stemW, $stemH)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $blackBrush.Dispose()
    $whiteBrush.Dispose()
    $borderPen.Dispose()
    $shacklePen.Dispose()
    $bgPath.Dispose()
    $bodyPath.Dispose()
    $g.Dispose()
    $bmp.Dispose()
    return ,$bytes
}

$sizes = @(16, 32, 48, 64, 256)
$pngList = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($sz in $sizes) {
    $frame = Render-IconPng $sz
    $pngList.Add($frame)
}

# Write standard Windows ICO container (with embedded PNG frames)
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header (6 bytes)
$bw.Write([UInt16]0)             # Reserved
$bw.Write([UInt16]1)             # Type = 1 (ICO)
$bw.Write([UInt16]$sizes.Count)  # Image count

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngList[$i]
    $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dim)              # Width
    $bw.Write($dim)              # Height
    $bw.Write([byte]0)           # Color count
    $bw.Write([byte]0)           # Reserved
    $bw.Write([UInt16]1)         # Color planes
    $bw.Write([UInt16]32)        # Bits per pixel
    $bw.Write([UInt32]$data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $data.Length
}

for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngList[$i])
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Host "Generated monochrome icon: $icoPath ($((Get-Item $icoPath).Length) bytes)"
