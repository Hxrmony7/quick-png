$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

# 1. Build latest QuickPNG.exe
& (Join-Path $root "build.ps1")

# 2. Locate Inno Setup Compiler (ISCC.exe)
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    throw "Inno Setup 6 (ISCC.exe) not found. Install it with: winget install JRSoftware.InnoSetup"
}

# 3. Compile installer
$issPath = Join-Path $root "installer\QuickPNG.iss"
& $iscc $issPath
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$setupExe = Join-Path $root "dist\QuickPNG-Setup.exe"
$sizeMb = [Math]::Round((Get-Item $setupExe).Length / 1MB, 2)
Write-Host "Built installer: $setupExe ($sizeMb MB)" -ForegroundColor Green
