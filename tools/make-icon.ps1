# Recorta a logo (o xadrez vem desenhado na imagem original) e gera logo.png + icon.ico
Add-Type -AssemblyName System.Drawing

$assets = Join-Path $PSScriptRoot '..\src\ScreenChat\Assets'
$source = New-Object System.Drawing.Bitmap (Join-Path $assets 'logo-original.png')

# Quadrado arredondado medido na original, com 1px de recuo para não levar o xadrez junto
$left = 380.0; $top = 65.0; $width = 648.0; $height = 640.0; $radius = 140.0
$size = 656

function New-Canvas([int]$side) {
    $bitmap = New-Object System.Drawing.Bitmap $side, $side, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    return $bitmap, $g
}

$cropped, $g = New-Canvas $size
$offsetX = ($size - $width) / 2
$offsetY = ($size - $height) / 2

$brush = New-Object System.Drawing.TextureBrush $source
$brush.TranslateTransform($offsetX - $left, $offsetY - $top)

$d = $radius * 2
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc($offsetX, $offsetY, $d, $d, 180, 90)
$path.AddArc($offsetX + $width - $d, $offsetY, $d, $d, 270, 90)
$path.AddArc($offsetX + $width - $d, $offsetY + $height - $d, $d, $d, 0, 90)
$path.AddArc($offsetX, $offsetY + $height - $d, $d, $d, 90, 90)
$path.CloseFigure()
$g.FillPath($brush, $path)
$g.Dispose()

function Get-PngBytes([int]$side) {
    $bitmap, $graphics = New-Canvas $side
    $attributes = New-Object System.Drawing.Imaging.ImageAttributes
    $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
    $rect = New-Object System.Drawing.Rectangle 0, 0, $side, $side
    $graphics.DrawImage($cropped, $rect, 0, 0, $size, $size, [System.Drawing.GraphicsUnit]::Pixel, $attributes)
    $graphics.Dispose()
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    return , $stream.ToArray()
}

[System.IO.File]::WriteAllBytes((Join-Path $assets 'logo.png'), (Get-PngBytes 512))

# .ico com entradas PNG
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) { , (Get-PngBytes $s) }

$ico = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $ico
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$side); $writer.Write([byte]$side)
    $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image) }
$writer.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $assets 'icon.ico'), $ico.ToArray())

$cropped.Dispose(); $source.Dispose()
'logo.png e icon.ico gerados'
