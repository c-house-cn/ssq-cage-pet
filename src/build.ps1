$ErrorActionPreference = 'Stop'
$proj = $PSScriptRoot
$rootDir = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $rootDir 'dist'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outExe = Join-Path $outDir 'SsqLottoPet.exe'
$icoPath = Join-Path $proj 'lotto.ico'

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(64, 64)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias

# Draw glossy Red Ball + Blue Ball icon
$redBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(228, 34, 54))
$blueBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(24, 108, 232))
$whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(250, 248, 244))
$goldPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(242, 202, 126), 2.5)

$g.FillEllipse($redBrush, 3, 5, 40, 40)
$g.DrawEllipse($goldPen, 3, 5, 40, 40)
$g.FillEllipse($whiteBrush, 13, 15, 20, 20)

$g.FillEllipse($blueBrush, 27, 25, 33, 33)
$g.DrawEllipse($goldPen, 27, 25, 33, 33)
$g.FillEllipse($whiteBrush, 35, 33, 17, 17)

$g.Dispose(); $redBrush.Dispose(); $blueBrush.Dispose(); $whiteBrush.Dispose(); $goldPen.Dispose()

$ms = New-Object System.IO.MemoryStream
$bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $ms.ToArray()
$ms.Dispose(); $bmp.Dispose()

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
$bw.Write([byte]64); $bw.Write([byte]64); $bw.Write([byte]0); $bw.Write([byte]0)
$bw.Write([uint16]1); $bw.Write([uint16]32)
$bw.Write([uint32]$pngBytes.Length); $bw.Write([uint32]22)
$bw.Write($pngBytes)
$bw.Close(); $fs.Close()

$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wpf = "$fw\WPF"
$csc = "$fw\csc.exe"
$sources = Get-ChildItem -Path $proj -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }

$args = @(
    '/nologo',
    '/codepage:65001',
    '/target:winexe',
    '/optimize+',
    '/platform:x64',
    "/win32icon:$icoPath",
    "/out:$outExe",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$fw\System.Xaml.dll",
    "/r:$fw\System.Windows.Forms.dll",
    "/r:$fw\System.Drawing.dll"
) + $sources

& $csc @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "BUILD SUCCESS: $outExe"
Get-Item $outExe | Select-Object Name, Length, LastWriteTime
