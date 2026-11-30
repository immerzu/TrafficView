$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outputDirectory = Join-Path $root "bin"
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)
$compiler = $compilerCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) {
    throw "Kein passender C#-Compiler gefunden."
}

$sourceFiles = @(
    "Program.cs",
    "NetworkClassifier.cs",
    "NativeRouting.cs",
    "EtwCollector.cs",
    "RealtimeEtwSession.cs",
    "TrafficCounters.cs"
) | ForEach-Object { Join-Path $root $_ }

$outputPath = Join-Path $outputDirectory "TrafficClassificationPrototype.exe"

& $compiler `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    /out:$outputPath `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Xml.dll `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Kompilierung fehlgeschlagen."
}

Write-Host "Fertig: $outputPath"

