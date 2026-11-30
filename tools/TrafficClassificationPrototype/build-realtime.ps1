param(
    [string]$TraceEventVersion = "2.0.49",
    [string]$PackageRoot = (Join-Path $env:TEMP "traceevent-pkgs")
)

$ErrorActionPreference = "Stop"

# Baut den Echtzeit-Prototypen (TV-NET-007).
# Microsoft.Diagnostics.Tracing.TraceEvent 2.0.49 (net45) wird als NuGet-Paket
# nach %TEMP% geladen; es wird nichts installiert.

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outputDirectory = Join-Path $root "bin"
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$packageDirectory = Join-Path $PackageRoot $TraceEventVersion
$traceEventDll = Join-Path $packageDirectory "lib\net45\Microsoft.Diagnostics.Tracing.TraceEvent.dll"
if (-not (Test-Path $traceEventDll)) {
    New-Item -ItemType Directory -Force -Path $packageDirectory | Out-Null
    $archive = Join-Path $PackageRoot ("TraceEvent-" + $TraceEventVersion + ".zip")
    Invoke-WebRequest -Uri ("https://www.nuget.org/api/v2/package/Microsoft.Diagnostics.Tracing.TraceEvent/" + $TraceEventVersion) -OutFile $archive -UseBasicParsing -TimeoutSec 60
    Expand-Archive -LiteralPath $archive -DestinationPath $packageDirectory -Force
}

if (-not (Test-Path $traceEventDll)) {
    throw "TraceEvent.dll nicht gefunden: $traceEventDll"
}

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)
$compiler = $compilerCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) {
    throw "Kein passender C#-Compiler gefunden."
}

$sourceFiles = @(
    "RealtimeNdisMain.cs",
    "NdisRealtimeCapture.cs",
    "NdisTrafficCounter.cs",
    "NdisPacketParser.cs",
    "NetworkClassifier.cs",
    "NativeRouting.cs"
) | ForEach-Object { Join-Path $root $_ }

$outputPath = Join-Path $outputDirectory "RealtimeNdisPrototype.exe"
$fastSerializationDll = Join-Path $packageDirectory "lib\net45\Microsoft.Diagnostics.FastSerialization.dll"

& $compiler `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    /out:$outputPath `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:$traceEventDll `
    /reference:$fastSerializationDll `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Kompilierung fehlgeschlagen."
}

Copy-Item -LiteralPath $traceEventDll -Destination $outputDirectory -Force
Copy-Item -LiteralPath $fastSerializationDll -Destination $outputDirectory -Force
Copy-Item -LiteralPath (Join-Path $packageDirectory "lib\net45\OSExtensions.dll") -Destination $outputDirectory -Force
Write-Host "Fertig: $outputPath"

