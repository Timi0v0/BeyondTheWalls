# Run with PowerShell 7 on Windows. Pack native pixel rows and six portrait cells.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$art = "$root/Design/角色美术/北山重逢-R02"
$assets = "$root/content/Reunion/assets"
New-Item -ItemType Directory -Path $assets -Force | Out-Null
$atlas = [Drawing.Bitmap]::FromFile("$art/表情原稿.png")
$symbols = '#akcsfmrwWnXRDd'
$palette = '2b171b 824123 57302a bf642d e9985d ffca92 9d512d f6ab73 ffe3aa fff1cd 211922 c49661 b63130 812229 501b23'
$preview = [Drawing.Bitmap]::new(1024,640)
$canvas = [Drawing.Graphics]::FromImage($preview)
try {
    if ($atlas.Width -ne 1536 -or $atlas.Height -ne 1024) { throw 'Unexpected portrait atlas size' }
    $canvas.Clear([Drawing.ColorTranslator]::FromHtml('#f6d495'))
    $canvas.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $canvas.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
    foreach ($name in 'Mikasa','Eren') {
        $girl = $name -eq 'Mikasa'
        $y = if ($girl) { 0 } else { 320 }
        $extra = if ($girl) { '30232b 48333a a87565 d49773 504259' } else { '46201b 6e3623 bd6034 ed8851 37675c' }
        $colors = foreach ($hex in "$palette $extra".Split(' ')) { [Drawing.ColorTranslator]::FromHtml('#'+$hex) }
        $rows = @(Get-Content -LiteralPath "$art/$name.txt")
        if ($rows.Count -ne 128) { throw 'Expected four directions' }
        $sheet = [Drawing.Bitmap]::new(64,128)
        try {
            for ($i=0; $i -lt 128; $i++) {
                $line = $rows[$i].Replace(' ','')
                if ($line.Length -ne 64) { throw "Invalid width at $i" }
                for ($x=0; $x -lt 64; $x++) {
                    if ($line[$x] -eq '.') { continue }
                    $index = ($symbols+'hglyb').IndexOf($line[$x])
                    if ($index -lt 0) { throw "Invalid palette index at $x $i" }
                    $sheet.SetPixel($x,$i,$colors[$index])
                }
            }
            $sheet.Save("$assets/$name.png",[Drawing.Imaging.ImageFormat]::Png)
            $canvas.DrawImage($sheet,[Drawing.Rectangle]::new(24,$y+32,128,256),[Drawing.Rectangle]::new(0,0,16,32),[Drawing.GraphicsUnit]::Pixel)
        } finally { $sheet.Dispose() }
        for ($i=0; $i -lt 3; $i++) {
            $cell = [Drawing.Bitmap]::new(64,64)
            $g = [Drawing.Graphics]::FromImage($cell)
            try {
                $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
                $crop = if ($girl) { [Drawing.Rectangle]::new(6+480*$i,-3,500,500) }
                        else { [Drawing.Rectangle]::new(38+480*$i,506,504,504) }
                $g.DrawImage($atlas,[Drawing.Rectangle]::new(0,0,64,64),$crop,[Drawing.GraphicsUnit]::Pixel)
                $suffix = @('portrait','01','02')[$i]
                $cell.Save("$assets/$name-$suffix.png",[Drawing.Imaging.ImageFormat]::Png)
                $canvas.DrawImage($cell,[Drawing.Rectangle]::new(176+280*$i,$y+32,256,256))
            } finally { $g.Dispose(); $cell.Dispose() }
        }
    }
    $preview.Save("$art/立绘与小人.png",[Drawing.Imaging.ImageFormat]::Png)
} finally { $canvas.Dispose(); $preview.Dispose(); $atlas.Dispose() }
