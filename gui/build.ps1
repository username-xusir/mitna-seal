# Build MITNA盖章机.exe — needs only the C# compiler that ships with .NET Framework 4.x (Windows 10/11 built-in)
# 嵌入资源：assets/LexendZetta.ttf（英文/数字字体）、assets/logo-256.png（窗口 logo）、gui/app.ico（exe 图标）
$ErrorActionPreference = "Stop"
$gui = $PSScriptRoot
$assets = Join-Path (Split-Path $gui -Parent) "assets"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }
$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"

foreach ($need in @("LexendZetta.ttf", "logo-256.png")) {
    if (-not (Test-Path (Join-Path $assets $need))) { throw "missing asset: $assets\$need" }
}
if (-not (Test-Path (Join-Path $gui "app.ico"))) { throw "missing icon: $gui\app.ico" }

$out = Join-Path $gui "MITNA盖章机.exe"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu "/out:$out" "/win32icon:$(Join-Path $gui 'app.ico')" `
    "/resource:$(Join-Path $assets 'LexendZetta.ttf'),LexendZetta.ttf" `
    "/resource:$(Join-Path $assets 'logo-256.png'),logo.png" `
    /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/r:$fx\System.IO.Compression.dll" (Join-Path $gui "Program.cs")
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Write-Host "built: $out ($((Get-Item -LiteralPath $out).Length) bytes)"