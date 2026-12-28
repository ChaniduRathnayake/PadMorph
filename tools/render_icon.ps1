# Renders tools/icon/*.svg to the app icon (PadMorph.ico), the mark the app
# and its web pages show (PadMorph-icon.png), and the logos. 16 to 32 pixels
# come from the simpler drawing. Needs Microsoft Edge, and no network.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$res = Join-Path $repo 'PadMorph.App\Resources'
$edge = "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
if (-not (Test-Path $edge)) { $edge = "C:\Program Files\Microsoft\Edge\Application\msedge.exe" }
$work = Join-Path $env:TEMP ("PadMorph_Icon_" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
Add-Type -AssemblyName System.Drawing

function Render([string]$name, [string]$body, [int]$size) {
    $html = Join-Path $work "$name.html"; $png = Join-Path $work "$name.png"
    [IO.File]::WriteAllText($html, "<body style='margin:0;background:transparent'>$body")
    Start-Process $edge -Wait -ArgumentList @(
        "--headless=new", "--disable-gpu", "--hide-scrollbars",
        "--user-data-dir=`"$(Join-Path $work "p-$name")`"", "--window-size=$size,$size",
        "--default-background-color=00000000", "--screenshot=`"$png`"", ([Uri]$html).AbsoluteUri)
    if (-not (Test-Path $png)) { throw "Edge wrote no $name" }
    [Drawing.Image]::FromFile($png)
}
function Scaled($image, [int]$size) {
    $b = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
    $wrap = New-Object Drawing.Imaging.ImageAttributes; $wrap.SetWrapMode('TileFlipXY')
    $g.DrawImage($image, (New-Object Drawing.Rectangle 0, 0, $size, $size), 0, 0, $image.Width, $image.Height, 'Pixel', $wrap)
    $g.Dispose(); $b
}
# The uncompressed form, which every program reads. Some misread a PNG in an
# icon under 256 pixels.
function Dib($b) {
    $n = $b.Width
    $m = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $m
    $w.Write([uint32]40); $w.Write([int]$n); $w.Write([int](2 * $n)); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]0); $w.Write([uint32](4 * $n * $n)); 1..4 | ForEach-Object { $w.Write([uint32]0) }
    $d = $b.LockBits((New-Object Drawing.Rectangle 0, 0, $n, $n), 'ReadOnly', 'Format32bppArgb')
    $row = New-Object byte[] (4 * $n)
    for ($y = $n - 1; $y -ge 0; $y--) {
        [Runtime.InteropServices.Marshal]::Copy([IntPtr]($d.Scan0.ToInt64() + $y * $d.Stride), $row, 0, $row.Length)
        $w.Write($row)
    }
    $b.UnlockBits($d)
    # The mask, all clear: the alpha above does its work.
    $w.Write((New-Object byte[] ([int]([Math]::Ceiling($n / 32) * 4 * $n))))
    , $m.ToArray()
}
function Svg([string]$file, [int]$size) {
    "<img src='$(([Uri](Join-Path $PSScriptRoot "icon\$file")).AbsoluteUri)' style='display:block;width:${size}px;height:${size}px'>"
}
$images = @()
try {
    $big = Render 'big' (Svg 'PadMorph.svg' 1024) 1024; $images += $big
    $small = Render 'small' (Svg 'PadMorph-small.svg' 1024) 1024; $images += $small
    $word = "<div style='width:800px;height:800px;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:28px;font:700 104px Bahnschrift,Segoe UI;color:#F4511E'>" + (Svg 'PadMorph.svg' 560) + "PadMorph</div>"
    $logo = Render 'logo' $word 800; $images += $logo

    $parts = foreach ($s in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
        $b = Scaled $(if ($s -le 32) { $small } else { $big }) $s
        $bytes = if ($s -eq 256) { $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $m.ToArray() } else { Dib $b }
        $b.Dispose()
        , @($s, $bytes)
    }
    $ico = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ico
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$parts.Count)
    $at = 6 + 16 * $parts.Count
    foreach ($p in $parts) {
        $w.Write([byte]($p[0] % 256)); $w.Write([byte]($p[0] % 256)); $w.Write([uint16]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$p[1].Length); $w.Write([uint32]$at)
        $at += $p[1].Length
    }
    foreach ($p in $parts) { $w.Write([byte[]]$p[1]) }
    [IO.File]::WriteAllBytes((Join-Path $res 'PadMorph.ico'), $ico.ToArray())

    $png = [Drawing.Imaging.ImageFormat]::Png
    $b = Scaled $big 512; $b.Save((Join-Path $res 'PadMorph-icon.png'), $png); $b.Save((Join-Path $repo 'screenshots\icon.png'), $png); $b.Dispose()
    $logo.Save((Join-Path $res 'PadMorph-logo.png'), $png); $logo.Save((Join-Path $repo 'screenshots\logo.png'), $png)
}
finally { $images | ForEach-Object { $_.Dispose() }; Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
Write-Host "Wrote PadMorph.ico, PadMorph-icon.png and the logos"
