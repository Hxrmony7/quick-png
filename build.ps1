$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path $root "QuickPNG.exe"
$iconPath = Join-Path $root "assets\app.ico"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

if (-not (Test-Path $iconPath)) {
    & (Join-Path $root "scripts\generate-icon.ps1")
}

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /win32icon:$iconPath `
    /out:$outExe `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    @sources

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$sizeKb = [Math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host "Built $outExe ($sizeKb KB)" -ForegroundColor Green
