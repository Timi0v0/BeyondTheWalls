# Windows / PowerShell 7. Compile the sprite rows and pack the portrait cells.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$assets = Join-Path $root 'content/Armin/assets'
New-Item -ItemType Directory -Path "$assets/Faces" -Force | Out-Null
$source = [Drawing.Bitmap]::FromFile("$root/Design/角色美术/阿尔敏-R01/表情原稿.png")
try {
    if ($source.Width -ne 1448 -or $source.Height -ne 1086) { throw 'Expected 4 x 3 portrait cells of 362 pixels.' }
    for ($i=0; $i -lt 12; $i++) {
        $cell = [Drawing.Bitmap]::new(64,64)
        $canvas = [Drawing.Graphics]::FromImage($cell)
        try {
            $canvas.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $canvas.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
            $rect = [Drawing.Rectangle]::new(($i % 4)*362,[math]::Floor($i/4)*362,362,362)
            $canvas.DrawImage($source,[Drawing.Rectangle]::new(0,0,64,64),$rect,[Drawing.GraphicsUnit]::Pixel)
            $path = if ($i -eq 0) { 'portrait' } else { 'Faces/{0:D2}' -f $i }
            $cell.Save("$assets/$path.png",[Drawing.Imaging.ImageFormat]::Png)
        } finally { $canvas.Dispose(); $cell.Dispose() }
    }
} finally { $source.Dispose() }

# Each cel is registered to the boot baseline. Directions are down/right/up/left.
$art = Join-Path $root 'Design/角色美术/阿尔敏-R01'
$views = [Drawing.Bitmap]::FromFile("$art/Q版三视图.png")
$walk = [Drawing.Bitmap]::FromFile("$art/Q版步伐.png")
$blink = [Drawing.Bitmap]::FromFile("$art/Q版表情.png")
$actions = [Drawing.Bitmap]::FromFile("$art/Q版动作.png")
$sheet = [Drawing.Bitmap]::new(320,1024)
$g = [Drawing.Graphics]::FromImage($sheet)
$g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
function Write-Cel([int]$slot, $texture, [int]$cx, [int]$y, [int]$h, [int]$w, [int]$height=122, [int]$dx=0) {
    $x = ($slot%4)*80+40-$w/2+$dx
    $top = [math]::Floor($slot/4)*128+126-$height
    $width = [int]($h*$w/$height)
    $src = [Drawing.Rectangle]::new($cx-$width/2,$y,$width,$h)
    $dest = [Drawing.Rectangle]::new($x,$top,$w,$height)
    $g.DrawImage($texture,$dest,$src,[Drawing.GraphicsUnit]::Pixel)
}
try {
    foreach ($i in 0,2,16,19,20,24,28) { Write-Cel $i $views 319 26 833 80 }
    Write-Cel 17 $views 319 26 833 80 121
    Write-Cel 18 $blink 275 10 682 80
    foreach ($i in 4,6) { Write-Cel $i $views 860 26 833 80 }
    foreach ($i in 8,10) { Write-Cel $i $views 1439 26 833 80 }
    foreach ($k in 0,1) {
        $y = 12+512*$k
        Write-Cel (1+2*$k) $walk 292 $y 476 78 120
        Write-Cel (5+2*$k) $walk 756 $y 467 80 120
        Write-Cel (9+2*$k) $walk 1229 $y 468 80 120
    }
    $unmirrored = $g.Save()
    $g.TranslateTransform(320,384)
    $g.ScaleTransform(-1,1)
    foreach ($i in 1,3) { Write-Cel $i $views 860 26 833 80 }
    Write-Cel 2 $walk 756 12 467 80 120
    Write-Cel 0 $walk 756 524 467 80 120
    $g.Restore($unmirrored)
    for ($i=0; $i -lt 3; $i++) {
        $x = @(238,630,1022)[$i]
        Write-Cel (21+$i) $actions $x 5 374 78
        Write-Cel (25+$i) $actions $x 423 374 78
        Write-Cel (29+$i) $actions $x 841 374 78
    }
    $sheet.Save("$assets/visitor.png",[Drawing.Imaging.ImageFormat]::Png)
} finally {
    $g.Dispose()
    foreach ($bitmap in $sheet,$views,$walk,$blink,$actions) { $bitmap.Dispose() }
}
