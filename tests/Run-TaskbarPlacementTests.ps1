$ErrorActionPreference = "Stop"

# Regressionstest TV-TASKBAR-001: Taskleisten-Platzierung bei Popup-Skalierung
# 90/100/110/125/150 % mit simulierter Taskleiste. Kompiliert die echten Quellen
# aus src\ mit dem Testtreiber und fuehrt ihn aus.

$repoRoot = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $repoRoot "src"
$testOutputDir = Join-Path $repoRoot "_build_staging\taskbar-placement-tests"
$testExePath = Join-Path $testOutputDir "TrafficView.TaskbarPlacementTests.exe"

New-Item -ItemType Directory -Force -Path $testOutputDir | Out-Null

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) { throw "csc.exe nicht gefunden." }

$sourceFiles = @(Get-ChildItem -LiteralPath $sourceDir -Filter "*.cs" -File | Sort-Object Name | ForEach-Object { $_.FullName })
$sourceFiles += (Join-Path $PSScriptRoot "TaskbarPlacementTests.cs")

& $compiler `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    /main:TrafficView.TaskbarPlacementTests `
    /out:$testExePath `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.Windows.Forms.dll `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Taskbar-Platzierungs-Test: Kompilierung fehlgeschlagen."
}

& $testExePath
if ($LASTEXITCODE -ne 0) {
    throw "Taskbar-Platzierungs-Tests fehlgeschlagen."
}
