# Build MITNA 盖章机.exe — needs only the C# compiler that ships with .NET Framework 4.x (Windows 10/11 built-in)
$ErrorActionPreference = "Stop"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }
$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"

# Generate app.ico if missing
if (-not (Test-Path (Join-Path $PSScriptRoot "app.ico"))) {
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap 64, 64
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::FromArgb(15, 23, 32))
    $r = New-Object System.Drawing.Rectangle 4, 4, 56, 56
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 20
    $path.AddArc($r.X, $r.Y, $d, $d, 180, 90); $path.AddArc($r.Right - $d, $r.Y, $d, $d, 270, 90)
    $path.AddArc($r.Right - $d, $r.Bottom - $d, $d, $d, 0, 90); $path.AddArc($r.X, $r.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(49, 208, 170)), 3.5), $path)
    $font = New-Object System.Drawing.Font("Microsoft YaHei UI", 26, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $g.DrawString("章", $font, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF 0, 2, 64, 64), $sf)
    $g.Dispose()
    $ico = [System.Drawing.Icon]::FromHandle($bmp.GetHicon())
    $fs = [IO.File]::Create((Join-Path $PSScriptRoot "app.ico")); $ico.Save($fs); $fs.Close()
}

$out = Join-Path $PSScriptRoot "MITNA盖章机.exe"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu "/out:$out" "/win32icon:$(Join-Path $PSScriptRoot 'app.ico')" `
    /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/r:$fx\System.IO.Compression.dll" (Join-Path $PSScriptRoot "Program.cs")
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Write-Host "built: $out ($((Get-Item $out).Length) bytes)"