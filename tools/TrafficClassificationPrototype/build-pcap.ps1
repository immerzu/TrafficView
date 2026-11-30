param(
    [string]$LibraryRoot = (Join-Path $env:TEMP "pcap-libs")
)

$ErrorActionPreference = "Stop"

# Baut den pcapng-Auswerter (netsh trace -> etl2pcapng -> PacketDotNet).
# PacketDotNet wird als NuGet-Paket nach %TEMP% geladen; es wird nichts installiert.

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outputDirectory = Join-Path $root "bin"
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$packetDotNet = Join-Path $LibraryRoot "PacketDotNet-1.0.0\lib\net45\PacketDotNet.dll"
if (-not (Test-Path $packetDotNet)) {
    $packageDir = Join-Path $LibraryRoot "PacketDotNet-1.0.0"
    New-Item -ItemType Directory -Force -Path $packageDir | Out-Null
    $archive = Join-Path $LibraryRoot "PacketDotNet-1.0.0.zip"
    Invoke-WebRequest -Uri "https://www.nuget.org/api/v2/package/PacketDotNet/1.0.0" -OutFile $archive -UseBasicParsing -TimeoutSec 60
    Expand-Archive -LiteralPath $archive -DestinationPath $packageDir -Force
}

if (-not (Test-Path $packetDotNet)) {
    throw "PacketDotNet.dll nicht gefunden: $packetDotNet"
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
    "PcapClassifier.cs",
    "PcapNgReader.cs"
) | ForEach-Object { Join-Path $root $_ }

$outputPath = Join-Path $outputDirectory "PcapClassifier.exe"

& $compiler `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    /out:$outputPath `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:$packetDotNet `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Kompilierung fehlgeschlagen."
}

Copy-Item -LiteralPath $packetDotNet -Destination $outputDirectory -Force
Write-Host "Fertig: $outputPath"
