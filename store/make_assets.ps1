# Ikony do pakietu MSIX. Pliki "altform-unplated" sprawiają, że Windows nie kładzie ikony
# na kolorowym (niebieskim) kafelku na pasku zadań i w menu Start.
param([string]$Src = "assets\logo.png", [string]$Out = "store\pkg\Assets")
Add-Type -AssemblyName System.Drawing
$src = [Drawing.Image]::FromFile((Resolve-Path $Src))
New-Item -ItemType Directory -Force -Path $Out | Out-Null

function Save-Icon([string]$name, [int]$w, [int]$h) {
    $b = New-Object Drawing.Bitmap($w, $h, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.Clear([Drawing.Color]::Transparent)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.SmoothingMode = 'HighQuality'; $g.PixelOffsetMode = 'HighQuality'
    $side = [Math]::Min($w, $h)
    $g.DrawImage($src, [int](($w - $side) / 2), [int](($h - $side) / 2), $side, $side)
    $b.Save((Join-Path $Out ($name + ".png")), [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $b.Dispose()
}

Save-Icon "Square44x44Logo" 44 44
Save-Icon "Square44x44Logo.scale-200" 88 88
Save-Icon "Square150x150Logo" 150 150
Save-Icon "Square150x150Logo.scale-200" 300 300
Save-Icon "Wide310x150Logo" 310 150
Save-Icon "Wide310x150Logo.scale-200" 620 300
Save-Icon "StoreLogo" 50 50
Save-Icon "StoreLogo.scale-200" 100 100
foreach ($t in 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256) {
    Save-Icon "Square44x44Logo.targetsize-$t" $t $t
    Save-Icon "Square44x44Logo.targetsize-${t}_altform-unplated" $t $t
    Save-Icon "Square44x44Logo.targetsize-${t}_altform-lightunplated" $t $t
}
$src.Dispose()
