# Draws 1-sucher.svg at every icon size and writes src\Klipsel\Assets\Klipsel.ico.
# Small sizes use a full-bleed tile and heavier strokes so they stay readable in the tray.
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\..\src\Klipsel\Assets\Klipsel.ico'
function Pt($x, $y) { New-Object Drawing.PointF ([single]$x), ([single]$y) }
$pngs = foreach ($s in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
  $small = $s -le 24
  $b = New-Object Drawing.Bitmap $s, $s
  $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
  $g.ScaleTransform($s / 256, $s / 256)
  $m, $a, $w, $r, $l = if ($small) { 0, 50, 26, 40, 46 } else { 8, 60, 20, 34, 40 }
  $e = 256 - $m; $d = 112
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $p.AddArc($m, $m, $d, $d, 180, 90); $p.AddArc($e - $d, $m, $d, $d, 270, 90); $p.AddArc($e - $d, $e - $d, $d, $d, 0, 90); $p.AddArc($m, $e - $d, $d, $d, 90, 90); $p.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(28, 29, 33))), $p)
  $pen = New-Object Drawing.Pen ([Drawing.Color]::White), $w; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
  $z = 256 - $a; $c = 32
  foreach ($k in @(@($a, $a, 1, 1, 180), @($z, $a, -1, 1, 270), @($z, $z, -1, -1, 0), @($a, $z, 1, -1, 90))) {
    $x, $y, $dx, $dy, $ang = $k
    $q = New-Object Drawing.Drawing2D.GraphicsPath
    $ax = if ($dx -gt 0) { $x } else { $x - $c }; $ay = if ($dy -gt 0) { $y } else { $y - $c }
    $h = Pt ($x + $dx * $l) $y; $v = Pt $x ($y + $dy * $l)
    if ($dx -eq $dy) { $q.AddLine($v, (Pt $x ($y + $dy * 16))); $q.AddArc($ax, $ay, $c, $c, $ang, 90); $q.AddLine((Pt ($x + $dx * 16) $y), $h) }
    else { $q.AddLine($h, (Pt ($x + $dx * 16) $y)); $q.AddArc($ax, $ay, $c, $c, $ang, 90); $q.AddLine((Pt $x ($y + $dy * 16)), $v) }
    $g.DrawPath($pen, $q)
  }
  $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 92, 77))), 128 - $r, 128 - $r, 2 * $r, 2 * $r)
  $ms = New-Object IO.MemoryStream; $b.Save($ms, 'Png'); , @($s, $ms.ToArray())
}
$fs = [IO.File]::Create($out); $o = New-Object IO.BinaryWriter $fs
$o.Write([uint16]0); $o.Write([uint16]1); $o.Write([uint16]$pngs.Count); $off = 6 + 16 * $pngs.Count
foreach ($p in $pngs) { $n = $p[0] % 256; $o.Write([byte]$n); $o.Write([byte]$n); $o.Write([uint16]0); $o.Write([uint16]1); $o.Write([uint16]32); $o.Write([uint32]$p[1].Length); $o.Write([uint32]$off); $off += $p[1].Length }
foreach ($p in $pngs) { $o.Write([byte[]]$p[1]) }
$o.Close()
