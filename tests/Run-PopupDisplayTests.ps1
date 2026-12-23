$ErrorActionPreference = "Stop"

# Regressionstests TV-UI-FIX-002: vollstaendige Geschwindigkeitsangaben,
# Transparenzregler 0..100 % ohne feste Taskleisten-Deckkraftgrenze,
# erhaltene gestalterische Transparenz und Lesbarkeit auf hellen/dunklen Taskleisten.
# Kompiliert die echten Quellen aus src\ mit dem Testtreiber.

$repoRoot = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $repoRoot "src"
$testOutputDir = Join-Path $repoRoot "_build_staging\popup-display-tests"
$testExePath = Join-Path $testOutputDir "TrafficView.PopupDisplayTests.exe"

New-Item -ItemType Directory -Force -Path $testOutputDir | Out-Null

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) { throw "csc.exe nicht gefunden." }

$sourceFiles = @(Get-ChildItem -LiteralPath $sourceDir -Filter "*.cs" -File | Sort-Object Name | ForEach-Object { $_.FullName })
$sourceFiles += (Join-Path $PSScriptRoot "PopupDisplayTests.cs")

& $compiler `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    /main:TrafficView.PopupDisplayTests `
    /out:$testExePath `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.Windows.Forms.dll `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Popup-Anzeige-Test: Kompilierung fehlgeschlagen."
}

& $testExePath
if ($LASTEXITCODE -ne 0) {
    throw "Popup-Anzeige-Tests fehlgeschlagen."
}
