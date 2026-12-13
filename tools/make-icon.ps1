# Gera src/Broomstick.App/Broomstick.ico (vassoura branca sobre fundo azul) em vários tamanhos.
# Uso: powershell -File tools\make-icon.ps1   — só é preciso rodar de novo se quiser mudar o desenho.
Add-Type -AssemblyName System.Drawing

function New-BroomPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($size / 256.0, $size / 256.0)   # desenho em coordenadas 256x256

    # Fundo: quadrado arredondado azul
    $r = 56; $d = 2 * $r
    $bg = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bg.AddArc(8, 8, $d, $d, 180, 90)
    $bg.AddArc(248 - $d, 8, $d, $d, 270, 90)
    $bg.AddArc(248 - $d, 248 - $d, $d, $d, 0, 90)
    $bg.AddArc(8, 248 - $d, $d, $d, 90, 90)
    $bg.CloseFigure()
    $blue = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0x33, 0x8c, 0xed))
    $g.FillPath($blue, $bg)

    $white = [System.Drawing.Color]::FromArgb(0xf5, 0xf5, 0xf5)
    $brush = New-Object System.Drawing.SolidBrush $white

    # Cabo: diagonal do canto superior direito até o meio
    $handle = New-Object System.Drawing.Pen $white, 20
    $handle.StartCap = 'Round'; $handle.EndCap = 'Round'
    $g.DrawLine($handle, 200, 52, 128, 124)

    # Cerdas: leque abrindo para o canto inferior esquerdo
    $bristles = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF 112, 100),
        (New-Object System.Drawing.PointF 156, 144),
        (New-Object System.Drawing.PointF 120, 212),
        (New-Object System.Drawing.PointF 44, 136))
    $g.FillPolygon($brush, $bristles)

    # Riscos nas cerdas (só nos tamanhos em que aparecem)
    if ($size -ge 48) {
        $line = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(0x33, 0x8c, 0xed)), 7
        $line.StartCap = 'Round'; $line.EndCap = 'Round'
        $g.DrawLine($line, 122, 136, 76, 152)
        $g.DrawLine($line, 134, 152, 104, 184)
    }

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$images = $sizes | ForEach-Object { ,(New-BroomPng $_) }

$out = Join-Path $PSScriptRoot '..\src\Broomstick.App\Broomstick.ico'
$fs = [System.IO.File]::Create($out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)   # cabeçalho ICO
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256))   # 256 é gravado como 0
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
$w.Dispose(); $fs.Dispose()
Write-Host "Ícone gerado: $((Resolve-Path $out).Path)"
