param(
    [string]$OutputRoot,
    [string]$ReleaseName,
    [switch]$SkipBuild,
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

. (Join-Path $root "ReleaseCommon.ps1")
$sourceDirectory = Join-Path $root "src"
$distDirectory = Join-Path $root "dist"
$readmeFile = Join-Path $root "README.md"
$buildAssetsScript = Join-Path $root "Build-DisplayModeAssets.ps1"
$buildScript = Join-Path $root "build.ps1"

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path (Split-Path -Parent $root) "01_Ausgabe"
}






function Assert-ReleaseVersionMatchesAssembly {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReadmeVersion,

        [Parameter(Mandatory = $true)]
        [string]$SourceDirectory
    )

    if ($ReadmeVersion -eq "dev") {
        return
    }

    $assemblyVersion = Get-TrafficViewAssemblyVersion -SourceDirectory $SourceDirectory
    if ($ReadmeVersion -ne $assemblyVersion) {
        throw "README-Version ($ReadmeVersion) passt nicht zur AssemblyVersion ($assemblyVersion)."
    }
}

function Get-RequiredReleaseRelativePaths {
    return @(
        "release-manifest.json",
        "TrafficView.exe",
        "TrafficView.exe.config",
        "TrafficView.Capture.exe",
        "Microsoft.Diagnostics.Tracing.TraceEvent.dll",
        "Microsoft.Diagnostics.FastSerialization.dll",
        "OSExtensions.dll",
        "LICENSE-perfview.txt",
        "TrafficView.languages.ini",
        "TrafficView.portable",
        "Manual.txt",
        "README.md",
        "LOLO-SOFT_00_SW.png",
        "DisplayModeAssets\Simple\TrafficView.panel.png",
        "DisplayModeAssets\Simple\TrafficView.panel.90.png",
        "DisplayModeAssets\Simple\TrafficView.panel.110.png",
        "DisplayModeAssets\Simple\TrafficView.panel.125.png",
        "DisplayModeAssets\Simple\TrafficView.panel.150.png",
        "DisplayModeAssets\Simple\TrafficView.center_core.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.panel.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.panel.90.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.panel.110.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.panel.125.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.panel.150.png",
        "DisplayModeAssets\SimpleBlue\TrafficView.center_core.png"
    )
}



function Test-RequiredReleaseFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReleaseDirectory
    )

    foreach ($relativePath in (Get-RequiredReleaseRelativePaths)) {
        $requiredPath = Join-Path $ReleaseDirectory $relativePath
        if (-not (Test-Path -LiteralPath $requiredPath)) {
            throw "Pflichtdatei fehlt in der Portable-Ausgabe: $requiredPath"
        }
    }
}

function Test-NoPrivateRuntimeFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReleaseDirectory
    )

    $forbiddenFiles = Get-ChildItem -LiteralPath $ReleaseDirectory -Recurse -File -Force | Where-Object {
        $_.Name -eq "TrafficView.settings.ini" -or
        $_.Name -eq "TrafficView.settings.ini_" -or
        $_.Name -eq "TrafficView.new.exe" -or
        $_.Name -eq "TrafficView.Capture.new.exe" -or
        $_.Name -eq "TrafficView.capture.ini" -or
        $_.Name -eq "TrafficView.capture.ini_" -or
        $_.Name -eq "TrafficView.log" -or
        $_.Name -like "Verbrauch*.txt" -or
        $_.Name -like "Verbrauch*.txt_" -or
        $_.Name -like "Verbrauch*.txt.gz" -or
        $_.Name -like "Verbrauch*.meta" -or
        $_.Name -like "*.build_backup" -or
        $_.Name -eq "TrafficView.exitwarnung.txt"
    }

    if ($forbiddenFiles) {
        $forbiddenList = ($forbiddenFiles | ForEach-Object { $_.FullName }) -join [Environment]::NewLine
        throw "Private Laufzeitdaten duerfen nicht in die Portable-Ausgabe:$([Environment]::NewLine)$forbiddenList"
    }
}

function Test-NoLegacyReleaseFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReleaseDirectory
    )

    $legacySkinDirectory = Join-Path $ReleaseDirectory "Skins"
    if (Test-Path -LiteralPath $legacySkinDirectory) {
        throw "Veralteter Skins-Ordner darf nicht in die Portable-Ausgabe: $legacySkinDirectory"
    }

    $legacyRootFiles = @(
        "TrafficView_Code.txt",
        "TrafficView.panel.png",
        "TrafficView.panel.90.png",
        "TrafficView.panel.110.png",
        "TrafficView.panel.125.png",
        "TrafficView.panel.150.png",
        "TrafficView.center_core.png"
    )

    foreach ($legacyRootFile in $legacyRootFiles) {
        $legacyPath = Join-Path $ReleaseDirectory $legacyRootFile
        if (Test-Path -LiteralPath $legacyPath) {
            throw "Veraltete Root-Asset-Datei darf nicht in die Portable-Ausgabe: $legacyPath"
        }
    }
}

function Assert-ReleaseExeVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReleaseDirectory,

        [Parameter(Mandatory = $true)]
        [string]$ExpectedVersion
    )

    if ($ExpectedVersion -eq "dev") {
        return
    }

    $exePath = Join-Path $ReleaseDirectory "TrafficView.exe"
    if (-not (Test-Path -LiteralPath $exePath)) {
        throw "TrafficView.exe fehlt fuer Versionspruefung: $exePath"
    }

    $fileVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath).FileVersion
    if ([string]::IsNullOrWhiteSpace($fileVersion) -or
        -not $fileVersion.StartsWith($ExpectedVersion + ".", [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "EXE-Dateiversion ($fileVersion) passt nicht zur Release-Version ($ExpectedVersion)."
    }
}


function Test-ZipEntryIsForbidden {
    param(
        [Parameter(Mandatory = $true)]
        [string]$EntryName
    )

    $normalizedEntryName = ConvertTo-ZipPath -Path $EntryName
    $leafName = ($normalizedEntryName -split "/")[-1]

    return (
        $normalizedEntryName -match "(^|/)Skins(/|$)" -or
        $leafName -eq "TrafficView_Code.txt" -or
        $leafName -eq "TrafficView.new.exe" -or
        $leafName -eq "TrafficView.Capture.new.exe" -or
        $leafName -eq "TrafficView.capture.ini" -or
        $leafName -eq "TrafficView.capture.ini_" -or
        $leafName -eq "TrafficView.settings.ini" -or
        $leafName -eq "TrafficView.settings.ini_" -or
        $leafName -eq "TrafficView.log" -or
        $leafName -like "Verbrauch*.txt" -or
        $leafName -like "Verbrauch*.txt_" -or
        $leafName -like "Verbrauch*.txt.gz" -or
        $leafName -like "Verbrauch*.meta" -or
        $leafName -like "*.build_backup" -or
        $leafName -eq "TrafficView.exitwarnung.txt"
    )
}

function Test-PortableZipContents {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ZipPath
    )

    if (-not (Test-Path -LiteralPath $ZipPath)) {
        throw "Portable-ZIP wurde nicht erstellt: $ZipPath"
    }

    $zipArchive = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        $entryNames = @($zipArchive.Entries | ForEach-Object { ConvertTo-ZipPath -Path $_.FullName })

        foreach ($requiredPath in (Get-RequiredReleaseRelativePaths)) {
            $requiredZipPath = ConvertTo-ZipPath -Path $requiredPath
            $hasRequiredEntry = @($entryNames | Where-Object {
                $_ -eq $requiredZipPath -or $_.EndsWith("/$requiredZipPath", [System.StringComparison]::OrdinalIgnoreCase)
            }).Count -gt 0

            if (-not $hasRequiredEntry) {
                throw "Pflichtdatei fehlt im Portable-ZIP: $requiredPath"
            }
        }

        $forbiddenEntries = @($entryNames | Where-Object { Test-ZipEntryIsForbidden -EntryName $_ })
        if ($forbiddenEntries.Count -gt 0) {
            throw "Private oder veraltete Dateien im Portable-ZIP gefunden: $($forbiddenEntries -join ', ')"
        }
    }
    finally {
        $zipArchive.Dispose()
    }
}

function Copy-ReleaseItem {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourceDirectory,

        [Parameter(Mandatory = $true)]
        [string]$TargetDirectory,

        [Parameter(Mandatory = $true)]
        [string]$RelativePath
    )

    $sourcePath = Join-Path $SourceDirectory $RelativePath
    $targetPath = Join-Path $TargetDirectory $RelativePath

    if (-not (Test-Path -LiteralPath $sourcePath)) {
        throw "Build-Ausgabedatei fehlt: $sourcePath"
    }

    Copy-Item -LiteralPath $sourcePath -Destination $targetPath -Recurse -Force
}

function Invoke-RequiredBuildStep {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Description,

        [Parameter(Mandatory = $true)]
        [string]$ScriptPath
    )

    & powershell -NoProfile -ExecutionPolicy Bypass -File $ScriptPath
    $exitCode = $LASTEXITCODE

    if ($exitCode -ne 0) {
        throw "$Description ist mit Exit-Code $exitCode fehlgeschlagen. Die Portable-Ausgabe wurde nicht erstellt; vorhandene Pakete bleiben unveraendert."
    }
}

if (-not $SkipBuild) {
    if (-not (Test-Path -LiteralPath $buildAssetsScript)) {
        throw "Asset-Build-Skript nicht gefunden: $buildAssetsScript"
    }

    if (-not (Test-Path -LiteralPath $buildScript)) {
        throw "Build-Skript nicht gefunden: $buildScript"
    }

    Invoke-RequiredBuildStep -Description "Der Asset-Build (Build-DisplayModeAssets.ps1)" -ScriptPath $buildAssetsScript
    Invoke-RequiredBuildStep -Description "Der Programm-Build (build.ps1)" -ScriptPath $buildScript
}

if (-not $SkipTests) {
    $testsScript = Join-Path $root "tests\Run-AllTests.ps1"
    if (-not (Test-Path -LiteralPath $testsScript)) {
        throw "Testskript nicht gefunden: $testsScript"
    }

    Invoke-RequiredBuildStep -Description "Der vollstaendige Testlauf (tests\Run-AllTests.ps1)" -ScriptPath $testsScript
}

if (-not (Test-Path -LiteralPath $distDirectory)) {
    throw "Build-Ausgabeordner nicht gefunden: $distDirectory"
}

$version = Get-TrafficViewReadmeVersion -ReadmePath $readmeFile
Assert-ReleaseVersionMatchesAssembly -ReadmeVersion $version -SourceDirectory $sourceDirectory
if ([string]::IsNullOrWhiteSpace($ReleaseName)) {
    $ReleaseName = "TrafficView_Portable_$version"
}

New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null

$fullOutputRoot = Get-FullPath -Path $OutputRoot
$releaseDirectory = Join-Path $fullOutputRoot $ReleaseName
$zipPath = Join-Path $fullOutputRoot ($ReleaseName + ".zip")
$sha256Path = $zipPath + ".sha256"

Assert-PathIsInside -ParentPath $fullOutputRoot -ChildPath $releaseDirectory
Assert-PathIsInside -ParentPath $fullOutputRoot -ChildPath $zipPath
Assert-PathIsInside -ParentPath $fullOutputRoot -ChildPath $sha256Path

# Neues Paket zunaechst vollstaendig im Staging erstellen und pruefen; das vorhandene
# Paket wird erst danach ersetzt.
$stagingRoot = Join-Path $fullOutputRoot (".staging-" + [Guid]::NewGuid().ToString("N"))
$stagingReleaseDirectory = Join-Path $stagingRoot $ReleaseName
$stagingZipPath = Join-Path $stagingRoot ($ReleaseName + ".zip")
$stagingSha256Path = $stagingZipPath + ".sha256"
$previousSuffix = ".vorher-" + [Guid]::NewGuid().ToString("N")
$previousReleaseDirectory = $releaseDirectory + $previousSuffix
$previousZipPath = $zipPath + $previousSuffix
$previousSha256Path = $sha256Path + $previousSuffix
$movedPrevious = @()
$placedNew = @()

try {
    New-Item -ItemType Directory -Force -Path $stagingRoot | Out-Null
    New-Item -ItemType Directory -Force -Path $stagingReleaseDirectory | Out-Null

    $releaseItems = @(
        "TrafficView.exe",
        "TrafficView.exe.config",
        "TrafficView.Capture.exe",
        "Microsoft.Diagnostics.Tracing.TraceEvent.dll",
        "Microsoft.Diagnostics.FastSerialization.dll",
        "OSExtensions.dll",
        "LICENSE-perfview.txt",
        "TrafficView.languages.ini",
        "TrafficView.portable",
        "Manual.txt",
        "README.md",
        "LOLO-SOFT_00_SW.png",
        "DisplayModeAssets"
    )

    foreach ($releaseItem in $releaseItems) {
        Copy-ReleaseItem `
            -SourceDirectory $distDirectory `
            -TargetDirectory $stagingReleaseDirectory `
            -RelativePath $releaseItem
    }

    New-ReleaseManifest -ReleaseDirectory $stagingReleaseDirectory -Version $version -ProjectRoot $root
    Test-RequiredReleaseFiles -ReleaseDirectory $stagingReleaseDirectory
    Test-NoPrivateRuntimeFiles -ReleaseDirectory $stagingReleaseDirectory
    Test-NoLegacyReleaseFiles -ReleaseDirectory $stagingReleaseDirectory
    Assert-ReleaseExeVersion -ReleaseDirectory $stagingReleaseDirectory -ExpectedVersion $version

    Compress-Archive -LiteralPath $stagingReleaseDirectory -DestinationPath $stagingZipPath -CompressionLevel Optimal
    Test-PortableZipContents -ZipPath $stagingZipPath

    $zipHash = (Get-FileHash -LiteralPath $stagingZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $zipFileName = Split-Path -Leaf $zipPath
    "$zipHash  $zipFileName" | Set-Content -LiteralPath $stagingSha256Path -Encoding ASCII

    # Veroeffentlichung: vorhandenes Paket beiseitelegen, neues einsetzen.
    try {
        if (Test-Path -LiteralPath $releaseDirectory) {
            Move-Item -LiteralPath $releaseDirectory -Destination $previousReleaseDirectory -Force
            $movedPrevious += @{ From = $previousReleaseDirectory; To = $releaseDirectory }
        }

        if (Test-Path -LiteralPath $zipPath) {
            Move-Item -LiteralPath $zipPath -Destination $previousZipPath -Force
            $movedPrevious += @{ From = $previousZipPath; To = $zipPath }
        }

        if (Test-Path -LiteralPath $sha256Path) {
            Move-Item -LiteralPath $sha256Path -Destination $previousSha256Path -Force
            $movedPrevious += @{ From = $previousSha256Path; To = $sha256Path }
        }

        Move-Item -LiteralPath $stagingReleaseDirectory -Destination $releaseDirectory
        $placedNew += $releaseDirectory
        Move-Item -LiteralPath $stagingZipPath -Destination $zipPath
        $placedNew += $zipPath
        Move-Item -LiteralPath $stagingSha256Path -Destination $sha256Path
        $placedNew += $sha256Path
    }
    catch {
        foreach ($placedPath in $placedNew) {
            if (Test-Path -LiteralPath $placedPath) {
                Remove-Item -LiteralPath $placedPath -Recurse -Force -ErrorAction SilentlyContinue
            }
        }

        foreach ($previousEntry in $movedPrevious) {
            if (Test-Path -LiteralPath $previousEntry.From) {
                Move-Item -LiteralPath $previousEntry.From -Destination $previousEntry.To -Force
            }
        }

        throw
    }

    foreach ($previousEntry in $movedPrevious) {
        if (Test-Path -LiteralPath $previousEntry.From) {
            Remove-Item -LiteralPath $previousEntry.From -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
finally {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host ""
Write-Host "Portable-Ausgabe erstellt:" $releaseDirectory
Write-Host "Portable-ZIP erstellt:" $zipPath


