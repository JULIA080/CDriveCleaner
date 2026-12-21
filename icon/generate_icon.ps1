# Generates an original MIT-licensed multi-resolution app.ico for DiskCacheCheck
param(
    [string]$OutIco = (Join-Path $PSScriptRoot "app.ico"),
    [string]$OutPreview = (Join-Path $PSScriptRoot "preview_original.png")
)

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2.0
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-SparklePath([float]$cx, [float]$cy, [float]$outerR, [float]$innerR) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pts = @(
        [System.Drawing.PointF]::new($cx, $cy - $outerR),
        [System.Drawing.PointF]::new($cx + $innerR, $cy - $innerR),
        [System.Drawing.PointF]::new($cx + $outerR, $cy),
        [System.Drawing.PointF]::new($cx + $innerR, $cy + $innerR),
        [System.Drawing.PointF]::new($cx, $cy + $outerR),
        [System.Drawing.PointF]::new($cx - $innerR, $cy + $innerR),
        [System.Drawing.PointF]::new($cx - $outerR, $cy),
        [System.Drawing.PointF]::new($cx - $innerR, $cy - $innerR)
    )
    $path.AddClosedCurve($pts, 0.15)
    return $path
}

function Draw-BroomShapes([System.Drawing.Graphics]$g, [System.Drawing.Brush]$brush) {
    # 1. Slightly tapered handle with rounded tip (in local broom space, pointing up-right after rotation)
    $handle = New-Object System.Drawing.Drawing2D.GraphicsPath
    # Top rounded cap from (-8, -94) to (8, -94)
    $handle.AddArc(-8, -102, 16, 16, 180, 180)
    # Taper slightly wider down to base at y = -28
    $handle.AddLine(8, -94, 11.5, -28)
    $handle.AddLine(11.5, -28, -11.5, -28)
    $handle.AddLine(-11.5, -28, -8, -94)
    $handle.CloseFigure()
    $g.FillPath($brush, $handle)
    $handle.Dispose()

    # 2. Curved dome collar / binding cap hugging the top of the bristles
    $collar = New-Object System.Drawing.Drawing2D.GraphicsPath
    # Arched top from (-35, -4) over (0, -25) to (35, -4)
    $collar.AddBezier(-35, -5, -26, -24, 26, -24, 35, -5)
    # Soft rounded bottom edge curving slightly
    $collar.AddBezier(35, -5, 36, 1, 32, 3, 27, 3)
    $collar.AddBezier(27, 3, 10, 0, -10, 0, -27, 3)
    $collar.AddBezier(-27, 3, -32, 3, -36, 1, -35, -5)
    $collar.CloseFigure()
    $g.FillPath($brush, $collar)
    $collar.Dispose()

    # 3. Flowing, curved sweeping bristle head (sweeping organically to the left!)
    #    with sleek tapered bristle-strand notches and soft rounded tips
    $bristles = New-Object System.Drawing.Drawing2D.GraphicsPath
    # Top edge under collar (leaving a crisp gap)
    $bristles.AddBezier(-31, 11, -10, 8, 10, 8, 31, 11)
    # Right outer edge: flares outward and curves smoothly down-left in sweeping motion
    $bristles.AddBezier(31, 11, 44, 34, 48, 64, 38, 88)
    # Soft rounded bottom-right tip curving into continuous sweeping arc
    $bristles.AddBezier(38, 88, 34, 94, 24, 93, 18, 89)
    # Right notch #1 (slender curved split tapering upward)
    $bristles.AddBezier(18, 89, 21, 73, 20, 58, 15, 48)
    $bristles.AddBezier(15, 48, 12, 61, 8, 74, 3, 85)
    # Middle tuft with smooth rounded bottom following the sweep arc
    $bristles.AddBezier(3, 85, -3, 87, -11, 85, -18, 81)
    # Left notch #2 (slender curved split tapering upward)
    $bristles.AddBezier(-18, 81, -13, 68, -11, 55, -14, 46)
    $bristles.AddBezier(-14, 46, -21, 57, -27, 67, -33, 75)
    # Leftmost sweeping tip (gracefully curled left like a real sweeping broom)
    $bristles.AddBezier(-33, 75, -45, 70, -59, 62, -68, 50)
    $bristles.AddBezier(-68, 50, -72, 44, -69, 37, -62, 36)
    # Left outer concave S-curve sweeping back up to top-left under collar
    $bristles.AddBezier(-62, 36, -45, 33, -37, 23, -31, 11)
    $bristles.CloseFigure()

    $g.FillPath($brush, $bristles)
    $bristles.Dispose()
}

function Render-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $scale = $size / 256.0
    $g.ScaleTransform($scale, $scale)

    # Rounded square background with vibrant blue gradient
    $bgPath = New-RoundedRectPath 8 8 240 240 54
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(24, 8),
        [System.Drawing.PointF]::new(232, 248),
        [System.Drawing.Color]::FromArgb(255, 41, 152, 255),
        [System.Drawing.Color]::FromArgb(255, 14, 99, 230)
    )
    $g.FillPath($bgBrush, $bgPath)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(35, 255, 255, 255), 2.5)
    $g.DrawPath($borderPen, $bgPath)
    $borderPen.Dispose()
    $bgBrush.Dispose()
    $bgPath.Dispose()

    # Broom drop shadow
    $state = $g.Save()
    $g.TranslateTransform(148, 134)
    $g.RotateTransform(26)
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(42, 6, 48, 128))
    Draw-BroomShapes $g $shadowBrush
    $shadowBrush.Dispose()
    $g.Restore($state)

    # Broom foreground (crisp white)
    $state = $g.Save()
    $g.TranslateTransform(146, 129)
    $g.RotateTransform(26)
    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    Draw-BroomShapes $g $whiteBrush
    $whiteBrush.Dispose()
    $g.Restore($state)

    # Clean 4-point sparkles in top-left
    $spShadow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(30, 6, 48, 128))
    $sp1Brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(250, 255, 255, 255))
    $sp2Brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(215, 255, 255, 255))

    $sparkles = @(
        @{ x = 76;  y = 86;  o = 23; i = 6.2; b = $sp1Brush },
        @{ x = 112; y = 54;  o = 13; i = 3.8; b = $sp2Brush },
        @{ x = 52;  y = 122; o = 10; i = 3.0; b = $sp2Brush }
    )

    foreach ($sp in $sparkles) {
        $shPath = New-SparklePath ($sp.x + 1.5) ($sp.y + 3.0) $sp.o $sp.i
        $g.FillPath($spShadow, $shPath)
        $shPath.Dispose()

        $path = New-SparklePath $sp.x $sp.y $sp.o $sp.i
        $g.FillPath($sp.b, $path)
        $path.Dispose()
    }

    $spShadow.Dispose()
    $sp1Brush.Dispose()
    $sp2Brush.Dispose()
    $g.Dispose()
    return $bmp
}

function Save-MultiSizeIco([int[]]$sizes, [string]$icoPath) {
    $pngList = New-Object System.Collections.Generic.List[byte[]]
    foreach ($sz in $sizes) {
        $bmp = Render-IconBitmap $sz
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngList.Add($ms.ToArray())
        $ms.Dispose()
        $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($icoPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$sizes.Length)

    $offset = 6 + 16 * $sizes.Length
    for ($i = 0; $i -lt $sizes.Length; $i++) {
        $sz = $sizes[$i]
        $data = $pngList[$i]
        $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
        $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$data.Length)
        $bw.Write([UInt32]$offset)
        $offset += $data.Length
    }
    foreach ($data in $pngList) {
        $bw.Write($data)
    }
    $bw.Close()
    $fs.Close()
}

$previewBmp = Render-IconBitmap 256
$previewBmp.Save($OutPreview, [System.Drawing.Imaging.ImageFormat]::Png)
$previewBmp.Dispose()

Save-MultiSizeIco @(16, 24, 32, 48, 64, 128, 256) $OutIco
Write-Output "Generated preview: $OutPreview"
Write-Output "Generated icon: $OutIco ($((Get-Item $OutIco).Length) bytes)"
