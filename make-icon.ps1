# Erzeugt NetSpeed.ico (16/20/24/32/48/64/256 px, PNG-komprimiert).
# Motiv: dunkles abgerundetes Quadrat, orangefarbener Pfeil hoch (Upload), blauer Pfeil runter (Download).
param([string]$Out = (Join-Path $PSScriptRoot 'NetSpeed.ico'))
Add-Type -AssemblyName System.Drawing

function New-Frame([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Hintergrund
    $r = [Math]::Max(2, $s * 0.22); $d = $r * 2; $w = $s - 1
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc(0, 0, $d, $d, 180, 90); $p.AddArc($w - $d, 0, $d, $d, 270, 90)
    $p.AddArc($w - $d, $w - $d, $d, $d, 0, 90); $p.AddArc(0, $w - $d, $d, $d, 90, 90); $p.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(32, 36, 44))), $p)

    # Pfeile: links hoch (orange), rechts runter (blau)
    $up = [System.Drawing.Color]::FromArgb(255, 150, 50)
    $dn = [System.Drawing.Color]::FromArgb(70, 175, 255)
    $m = $s * 0.14; $top = $m; $bot = $s - $m
    $aw = $s * 0.36            # Pfeilbreite
    $sw = [Math]::Max(1.5, $s * 0.13)  # Schaftbreite
    $hh = $s * 0.30            # Höhe Pfeilspitze

    foreach ($a in @(@{ x = $s * 0.30; c = $up; dir = -1 }, @{ x = $s * 0.70; c = $dn; dir = 1 })) {
        $b = New-Object System.Drawing.SolidBrush $a.c
        $cx = $a.x
        if ($a.dir -lt 0) {
            $tip = $top; $base = $top + $hh
            $g.FillPolygon($b, [System.Drawing.PointF[]]@(
                (New-Object System.Drawing.PointF $cx, $tip),
                (New-Object System.Drawing.PointF ($cx + $aw / 2), $base),
                (New-Object System.Drawing.PointF ($cx - $aw / 2), $base)))
            $g.FillRectangle($b, [single]($cx - $sw / 2), [single]($base - 0.5), [single]$sw, [single]($bot - $base + 0.5))
        } else {
            $tip = $bot; $base = $bot - $hh
            $g.FillPolygon($b, [System.Drawing.PointF[]]@(
                (New-Object System.Drawing.PointF $cx, $tip),
                (New-Object System.Drawing.PointF ($cx + $aw / 2), $base),
                (New-Object System.Drawing.PointF ($cx - $aw / 2), $base)))
            $g.FillRectangle($b, [single]($cx - $sw / 2), [single]$top, [single]$sw, [single]($base - $top + 0.5))
        }
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    if ($s -ge 256) {
        # 256 px als PNG (spart Platz, wird von Windows unterstützt)
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    } else {
        # Kleinere Größen als klassischer 32-Bit-DIB: .NET Framework (System.Drawing.Icon) liest PNG-Frames nicht
        $w2 = New-Object System.IO.BinaryWriter $ms
        $w2.Write([uint32]40); $w2.Write([int32]$s); $w2.Write([int32]($s * 2))
        $w2.Write([uint16]1); $w2.Write([uint16]32); $w2.Write([uint32]0)
        $w2.Write([uint32]0); $w2.Write([int32]0); $w2.Write([int32]0); $w2.Write([uint32]0); $w2.Write([uint32]0)
        for ($y = $s - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $s; $x++) {
                $px = $bmp.GetPixel($x, $y)
                $w2.Write([byte]$px.B); $w2.Write([byte]$px.G); $w2.Write([byte]$px.R); $w2.Write([byte]$px.A)
            }
        }
        $maskRow = [int]([Math]::Ceiling($s / 32.0) * 4)
        $w2.Write((New-Object byte[] ($maskRow * $s)))
        $w2.Flush()
    }
    $bmp.Dispose()
    , $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 48, 64, 256
$frames = foreach ($s in $sizes) { , (New-Frame $s) }

$fs = [System.IO.File]::Create($Out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $frames[$i].Length
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$len); $bw.Write([uint32]$offset)
    $offset += $len
}
foreach ($f in $frames) { $bw.Write($f) }
$bw.Close()
Write-Host "Geschrieben: $Out"

