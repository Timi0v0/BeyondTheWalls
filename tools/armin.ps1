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

# Each block is one direction or gesture. The four columns are individual frames.
$symbols = '#ahglysfmrwWnbkXcvtM'
$palette = '371c19 804021 ba6118 ec8b17 ffb02a fff3a5 e9985d ffca92 9d512d f6ab73 ffe3aa fff1cd 1c2032 385070 593021 c49661 b85825 70963d 54753c b0242b'.Split(' ')
$colors = foreach ($hex in $palette) { [Drawing.ColorTranslator]::FromHtml('#' + $hex) }
$rows = @(Get-Content -LiteralPath "$root/Design/角色美术/阿尔敏-R01/动作像素.txt" | Where-Object { $_ })
if ($rows.Count -ne 256) { throw 'Expected 8 rows of 32 pixels.' }
$sheet = [Drawing.Bitmap]::new(64,256)
try {
    for ($y=0; $y -lt $rows.Count; $y++) {
        $row = $rows[$y].Replace(' ','')
        if ($row.Length -ne 64) { throw "Bad row width at $y" }
        for ($x=0; $x -lt 64; $x++) {
            if ($row[$x] -eq '.') { continue }
            $index = $symbols.IndexOf($row[$x])
            if ($index -lt 0) { throw "Unknown palette index at $x, $y" }
            $sheet.SetPixel($x,$y,$colors[$index])
        }
    }
    $sheet.Save("$assets/visitor.png",[Drawing.Imaging.ImageFormat]::Png)
} finally { $sheet.Dispose() }

# Each block is one direction or gesture. The four columns are individual frames.
$symbols = '#ahglysfmrwWnbkXcvtM'
$palette = '371c19 804021 ba6118 ec8b17 ffb02a fff3a5 e9985d ffca92 9d512d f6ab73 ffe3aa fff1cd 1c2032 385070 593021 c49661 b85825 70963d 54753c b0242b'.Split(' ')
$colors = foreach ($hex in $palette) { [Drawing.ColorTranslator]::FromHtml('#' + $hex) }
$rows = @(Get-Content -LiteralPath "$root/Design/角色美术/阿尔敏-R01/动作像素.txt" | Where-Object { $_ })
if ($rows.Count -ne 256) { throw 'Expected 8 rows of 32 pixels.' }
$sheet = [Drawing.Bitmap]::new(64,256)
try {
    for ($y=0; $y -lt $rows.Count; $y++) {
        $row = $rows[$y].Replace(' ','')
        if ($row.Length -ne 64) { throw "Bad row width at $y" }
        for ($x=0; $x -lt 64; $x++) {
            if ($row[$x] -eq '.') { continue }
            $index = $symbols.IndexOf($row[$x])
            if ($index -lt 0) { throw "Unknown palette index at $x, $y" }
            $sheet.SetPixel($x,$y,$colors[$index])
        }
    }
    $sheet.Save("$assets/visitor.png",[Drawing.Imaging.ImageFormat]::Png)
} finally { $sheet.Dispose() }
