$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceDir = Join-Path $root "src"
$projectFile = Join-Path $root "TrafficView.csproj"
$outputDir = Join-Path $root "dist"
$outputFile = Join-Path $outputDir "TrafficView.exe"
$buildStagingDirectory = Join-Path $root "_build_staging"
$stagedOutputFile = Join-Path $buildStagingDirectory "TrafficView.exe"
$fallbackOutputFile = Join-Path $outputDir "TrafficView.new.exe"
$captureSourceDirectory = Join-Path $root "Capture"
$captureStagedOutputFile = Join-Path $buildStagingDirectory "TrafficView.Capture.exe"
$captureOutputFile = Join-Path $outputDir "TrafficView.Capture.exe"
$captureFallbackOutputFile = Join-Path $outputDir "TrafficView.Capture.new.exe"
$traceEventLibraryDirectory = Join-Path $root "lib\TraceEvent"
$captureLibraryFiles = @(
    "Microsoft.Diagnostics.Tracing.TraceEvent.dll",
    "Microsoft.Diagnostics.FastSerialization.dll",
    "OSExtensions.dll",
    "LICENSE-perfview.txt"
)
$settingsOutputFile = Join-Path $outputDir "TrafficView.settings.ini"
$settingsBackupOutputFile = Join-Path $outputDir "TrafficView.settings.ini_"
$usageOutputFile = Join-Path $outputDir "Verbrauch.txt"
$usageBackupOutputFile = Join-Path $outputDir "Verbrauch.txt_"
$usageArchiveOutputFile = Join-Path $outputDir "Verbrauch.archiv.txt"
$usageArchiveBackupOutputFile = Join-Path $outputDir "Verbrauch.archiv.txt_"
$manifestFile = Join-Path $root "TrafficView.manifest"
$iconFile = Join-Path $root "TrafficView.ico"
$configSourceFile = Join-Path $root "TrafficView.exe.config"
$configOutputFile = Join-Path $outputDir "TrafficView.exe.config"
$languageSourceFile = Join-Path $root "TrafficView.languages.ini"
$languageOutputFile = Join-Path $outputDir "TrafficView.languages.ini"
$manualSourceFile = Join-Path $root "Manual.txt"
$manualOutputFile = Join-Path $outputDir "Manual.txt"
$readmeSourceFile = Join-Path $root "README.md"
$readmeOutputFile = Join-Path $outputDir "README.md"
$skinsSourceDirectory = Join-Path $root "Skins"
$skinsOutputDirectory = Join-Path $outputDir "Skins"
$displayModeAssetsSourceDirectory = Join-Path $root "DisplayModeAssets"
$displayModeAssetsOutputDirectory = Join-Path $outputDir "DisplayModeAssets"
$legacyPanelAssetFiles = @(
    "TrafficView.panel.png",
    "TrafficView.panel.90.png",
    "TrafficView.panel.110.png",
    "TrafficView.panel.125.png",
    "TrafficView.panel.150.png"
)
$menuAssetFiles = @(
    "LOLO-SOFT_00_SW.png"
)
$sourceFiles = @()
$requiredDisplayModeAssets = [ordered]@{
    "Simple" = [ordered]@{
        "TrafficView.panel.90.png" = @{
            Width = 92
            Height = 50
        }
        "TrafficView.panel.png" = @{
            Width = 102
            Height = 56
        }
        "TrafficView.panel.110.png" = @{
            Width = 112
            Height = 62
        }
        "TrafficView.panel.125.png" = @{
            Width = 128
            Height = 70
        }
        "TrafficView.panel.150.png" = @{
            Width = 153
            Height = 84
        }
        "TrafficView.center_core.png" = @{
            Width = 512
            Height = 512
        }
    }
    "SimpleBlue" = [ordered]@{
        "TrafficView.panel.90.png" = @{
            Width = 92
            Height = 50
        }
        "TrafficView.panel.png" = @{
            Width = 102
            Height = 56
        }
        "TrafficView.panel.110.png" = @{
            Width = 112
            Height = 62
        }
        "TrafficView.panel.125.png" = @{
            Width = 128
            Height = 70
        }
        "TrafficView.panel.150.png" = @{
            Width = 153
            Height = 84
        }
        "TrafficView.center_core.png" = @{
            Width = 512
            Height = 512
        }
    }
}
$deleteStagingDirectoryName = ".delete"

Add-Type -AssemblyName System.Drawing

function Get-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$BasePath,

        [Parameter(Mandatory = $true)]
        [string]$ChildPath
    )

    $baseFullPath = [System.IO.Path]::GetFullPath($BasePath)
    if (-not $baseFullPath.EndsWith([System.IO.Path]::DirectorySeparatorChar.ToString())) {
        $baseFullPath += [System.IO.Path]::DirectorySeparatorChar
    }

    $baseUri = New-Object System.Uri($baseFullPath)
    $childUri = New-Object System.Uri([System.IO.Path]::GetFullPath($ChildPath))
    return [System.Uri]::UnescapeDataString($baseUri.MakeRelativeUri($childUri).ToString()).Replace("/", [System.IO.Path]::DirectorySeparatorChar)
}

function Get-ProjectCompileSourceFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectFilePath,

        [Parameter(Mandatory = $true)]
        [string]$ProjectRoot
    )

    if (-not (Test-Path -LiteralPath $ProjectFilePath)) {
        throw "Projektdatei nicht gefunden: $ProjectFilePath"
    }

    $sourceDirectoryPath = Join-Path $ProjectRoot "src"
    if (-not (Test-Path -LiteralPath $sourceDirectoryPath)) {
        throw "Quellcode-Ordner nicht gefunden: $sourceDirectoryPath"
    }

    [xml]$projectXml = Get-Content -LiteralPath $ProjectFilePath
    $namespaceManager = New-Object System.Xml.XmlNamespaceManager($projectXml.NameTable)
    $namespaceManager.AddNamespace("msb", $projectXml.Project.NamespaceURI)
    $compileNodes = $projectXml.SelectNodes("//msb:Compile[@Include]", $namespaceManager)
    $files = @()
    $includedByFullPath = @{}

    foreach ($compileNode in $compileNodes) {
        $includePath = $compileNode.Include
        if ([string]::IsNullOrWhiteSpace($includePath)) {
            continue
        }

        $sourcePath = Join-Path $ProjectRoot $includePath
        if (-not (Test-Path -LiteralPath $sourcePath)) {
            throw "Projekt-Quelldatei fehlt: $sourcePath"
        }

        $fullSourcePath = [System.IO.Path]::GetFullPath($sourcePath)
        if ($includedByFullPath.ContainsKey($fullSourcePath)) {
            throw "Projektdatei enthaelt doppelte Compile-Eintraege fuer: $includePath"
        }

        $includedByFullPath[$fullSourcePath] = $includePath
        $files += $fullSourcePath
    }

    $unlistedSourceFiles = @(
        Get-ChildItem -LiteralPath $sourceDirectoryPath -Filter "*.cs" -File |
            Where-Object {
                $fullSourcePath = [System.IO.Path]::GetFullPath($_.FullName)
                -not $includedByFullPath.ContainsKey($fullSourcePath)
            } |
            ForEach-Object { $_.FullName }
    )

    if ($unlistedSourceFiles.Count -gt 0) {
        $relativeFiles = $unlistedSourceFiles | ForEach-Object {
            Get-RelativePath -BasePath $ProjectRoot -ChildPath $_
        }
        throw "Neue Quelldateien sind nicht in TrafficView.csproj eingetragen: $($relativeFiles -join ', ')"
    }

    return $files
}

function Test-FileLocked {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        return $false
    }

    $stream = $null
    try {
        $stream = [System.IO.File]::Open(
            $Path,
            [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None)
        return $false
    }
    catch [System.IO.IOException] {
        return $true
    }
    finally {
        if ($stream -ne $null) {
            $stream.Dispose()
        }
    }
}

function Get-ProcessesUsingPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path)) {
        return @()
    }

    $normalizedPath = [System.IO.Path]::GetFullPath($Path)

    return @(
        Get-Process |
            Where-Object {
                -not [string]::IsNullOrWhiteSpace($_.Path) -and
                ([System.IO.Path]::GetFullPath($_.Path)) -ieq $normalizedPath
            } |
            Sort-Object Id
    )
}

function Publish-BuiltExecutable {
    param(
        [Parameter(Mandatory = $true)]
        [string]$StagedPath,

        [Parameter(Mandatory = $true)]
        [string]$OutputPath,

        [Parameter(Mandatory = $true)]
        [string]$FallbackPath
    )

    if (-not (Test-Path -LiteralPath $StagedPath)) {
        throw "Die neu kompilierte EXE wurde im Staging nicht gefunden: $StagedPath"
    }

    if (Test-FileLocked -Path $OutputPath) {
        Copy-Item -LiteralPath $StagedPath -Destination $FallbackPath -Force

        $processes = Get-ProcessesUsingPath -Path $OutputPath
        $processHint = ""
        if ($processes.Count -gt 0) {
            $processHint = " Aktive Prozesse: " + (($processes | ForEach-Object { "$($_.ProcessName)#$($_.Id)" }) -join ", ")
        }

        throw "Die fertige EXE konnte nicht nach '$OutputPath' kopiert werden, weil die Datei noch verwendet wird. Eine aktuelle Ersatzdatei liegt unter '$FallbackPath'.$processHint"
    }

    Copy-Item -LiteralPath $StagedPath -Destination $OutputPath -Force

    if (Test-Path -LiteralPath $FallbackPath) {
        Remove-Item -LiteralPath $FallbackPath -Force
    }
}

function Remove-DeleteStagingDirectory {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SkinsDirectoryPath
    )

    $deleteStagingDirectoryPath = Join-Path $SkinsDirectoryPath $deleteStagingDirectoryName
    if (-not (Test-Path $deleteStagingDirectoryPath)) {
        return
    }

    try {
        Remove-Item -LiteralPath $deleteStagingDirectoryPath -Recurse -Force
    }
    catch {
        throw "Temporäres Skin-Löschverzeichnis konnte nicht bereinigt werden: $deleteStagingDirectoryPath"
    }
}

. (Join-Path $root "SkinValidation.ps1")

function Test-AllSkinDirectories {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SkinsDirectoryPath
    )

    Remove-DeleteStagingDirectory -SkinsDirectoryPath $SkinsDirectoryPath

    $skinDirectories = Get-ChildItem -Path $SkinsDirectoryPath -Directory |
        Where-Object { $_.Name -ne $deleteStagingDirectoryName } |
        Sort-Object Name
    if (-not $skinDirectories -or $skinDirectories.Count -eq 0) {
        return @()
    }

    $seenSkinIds = @{}
    $seenOutputDirectoryNames = @{}
    $skinMetadataList = @()
    foreach ($skinDirectory in $skinDirectories) {
        Test-SkinDirectory -SkinDirectoryPath $skinDirectory.FullName
        $skinMetadata = Get-SkinMetadata -SkinDirectoryPath $skinDirectory.FullName
        $skinOutputDirectoryName = Get-SkinFolderNameFromFallback -Value $skinMetadata.DisplayNameFallback

        if ($seenSkinIds.ContainsKey($skinMetadata.Id)) {
            throw "Doppelte Skin-ID erkannt: $($skinMetadata.Id)"
        }

        if ($seenOutputDirectoryNames.ContainsKey($skinOutputDirectoryName)) {
            throw "Doppelter Ausgabeordnername erkannt: $skinOutputDirectoryName"
        }

        $seenSkinIds[$skinMetadata.Id] = $true
        $seenOutputDirectoryNames[$skinOutputDirectoryName] = $true
        $skinMetadataList += $skinMetadata
    }

    return $skinMetadataList
}

function Test-DisplayModeAssets {
    param(
        [Parameter(Mandatory = $true)]
        [string]$DisplayModeAssetsDirectoryPath
    )

    if (-not (Test-Path $DisplayModeAssetsDirectoryPath)) {
        throw "DisplayModeAssets-Ordner nicht gefunden: $DisplayModeAssetsDirectoryPath"
    }

    foreach ($displayModeEntry in $requiredDisplayModeAssets.GetEnumerator()) {
        $displayModeDirectoryPath = Join-Path $DisplayModeAssetsDirectoryPath $displayModeEntry.Key
        if (-not (Test-Path $displayModeDirectoryPath)) {
            throw "DisplayModeAssets-Modusordner nicht gefunden: $displayModeDirectoryPath"
        }

        foreach ($assetEntry in $displayModeEntry.Value.GetEnumerator()) {
            $assetPath = Join-Path $displayModeDirectoryPath $assetEntry.Key
            if (-not (Test-Path $assetPath)) {
                throw "DisplayModeAsset fehlt: $assetPath"
            }

            $bitmap = $null
            try {
                $bitmap = New-Object System.Drawing.Bitmap($assetPath)
                if ($bitmap.Width -ne $assetEntry.Value.Width -or $bitmap.Height -ne $assetEntry.Value.Height) {
                    throw "DisplayModeAsset hat falsche Groesse: $assetPath ($($bitmap.Width)x$($bitmap.Height) statt $($assetEntry.Value.Width)x$($assetEntry.Value.Height))"
                }
            }
            finally {
                if ($bitmap -ne $null) {
                    $bitmap.Dispose()
                }
            }
        }
    }
}

function Copy-SkinDirectoriesToOutput {
    param(
        [Parameter(Mandatory = $true)]
        [Object[]]$SkinMetadataList,

        [Parameter(Mandatory = $true)]
        [string]$OutputDirectoryPath
    )

    New-Item -ItemType Directory -Force -Path $OutputDirectoryPath | Out-Null

    foreach ($skinMetadata in $SkinMetadataList) {
        $outputDirectoryName = Get-SkinFolderNameFromFallback -Value $skinMetadata.DisplayNameFallback
        $skinOutputPath = Join-Path $OutputDirectoryPath $outputDirectoryName
        Copy-Item -Path $skinMetadata.DirectoryPath -Destination $skinOutputPath -Recurse -Force
    }
}

$buildBackupTargets = @(
    $settingsOutputFile,
    $settingsBackupOutputFile,
    $usageOutputFile,
    $usageBackupOutputFile,
    $usageArchiveOutputFile,
    $usageArchiveBackupOutputFile
)

# Nutzerdaten im Ausgabeordner (Einstellungen, Verbrauchsdaten, komprimierte
# Archive) werden vom Build weder verschoben noch geloescht noch neu
# geschrieben. Hier werden ausschliesslich verwaiste Sicherungen aus frueheren
# Builds zurueckgeholt; vorhandene Dateien und jede Sicherung bleiben
# unveraendert, insbesondere wird keine Sicherung ueberschrieben oder entfernt.
foreach ($target in $buildBackupTargets) {
    $backupPath = $target + ".build_backup"

    if (-not (Test-Path -LiteralPath $backupPath)) {
        continue
    }

    if (Test-Path -LiteralPath $target) {
        Write-Host "[Hinweis] Sicherung und Original existieren, beide bleiben unveraendert: $target"
        continue
    }

    $backupLength = (Get-Item -LiteralPath $backupPath).Length
    if ($backupLength -le 0) {
        Write-Warning "[Sicherung] Leere Sicherung wird nicht wiederhergestellt: $backupPath"
        continue
    }

    Copy-Item -LiteralPath $backupPath -Destination $target
    Write-Host "[Wiederherstellung] $target aus .build_backup (Sicherung bleibt erhalten)"
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
New-Item -ItemType Directory -Force -Path $buildStagingDirectory | Out-Null

# Laufzeit-Logs bleiben erhalten: Sie sind Diagnosedaten und werden nicht in
# Portable-Pakete uebernommen (dort greifen die Ausschlussfilter).

if (Test-Path $skinsOutputDirectory) {
    Remove-Item -LiteralPath $skinsOutputDirectory -Recurse -Force
}

foreach ($legacyPanelAssetFile in $legacyPanelAssetFiles) {
    $legacyPanelAssetOutputFile = Join-Path $outputDir $legacyPanelAssetFile
    if (Test-Path $legacyPanelAssetOutputFile) {
        Remove-Item -LiteralPath $legacyPanelAssetOutputFile -Force
    }
}

if (Test-Path -LiteralPath $stagedOutputFile) {
    Remove-Item -LiteralPath $stagedOutputFile -Force
}

if (Test-Path -LiteralPath $captureStagedOutputFile) {
    Remove-Item -LiteralPath $captureStagedOutputFile -Force
}

if (Test-Path -LiteralPath $fallbackOutputFile) {
    Remove-Item -LiteralPath $fallbackOutputFile -Force
}

if (Test-Path -LiteralPath $captureFallbackOutputFile) {
    Remove-Item -LiteralPath $captureFallbackOutputFile -Force
}

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)

$compiler = $compilerCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $compiler) {
    throw "Kein passender C#-Compiler gefunden. Erwartet wurde csc.exe aus dem .NET Framework 4.x."
}

if (-not (Test-Path $manifestFile)) {
    throw "Manifest fuer DPI-Unterstuetzung nicht gefunden: $manifestFile"
}

if (-not (Test-Path $iconFile)) {
    throw "Programm-Icon nicht gefunden: $iconFile"
}

if (-not (Test-Path $configSourceFile)) {
    throw "EXE-Konfigurationsdatei nicht gefunden: $configSourceFile"
}

if (-not (Test-Path $languageSourceFile)) {
    throw "Sprachdatei nicht gefunden: $languageSourceFile"
}

if (-not (Test-Path $manualSourceFile)) {
    throw "Manual-Datei nicht gefunden: $manualSourceFile"
}

if (-not (Test-Path $readmeSourceFile)) {
    throw "README-Datei nicht gefunden: $readmeSourceFile"
}

if (-not (Test-Path $captureSourceDirectory)) {
    throw "Quellordner des Erfassungsprozesses nicht gefunden: $captureSourceDirectory"
}

foreach ($captureLibraryFile in $captureLibraryFiles) {
    $captureLibraryPath = Join-Path $traceEventLibraryDirectory $captureLibraryFile
    if (-not (Test-Path $captureLibraryPath)) {
        throw "Erfassungsbibliothek nicht gefunden: $captureLibraryPath"
    }
}

$captureSourceFiles = Get-ChildItem -LiteralPath $captureSourceDirectory -Filter "*.cs" -File |
    Sort-Object Name |
    Select-Object -ExpandProperty FullName
if (-not $captureSourceFiles -or $captureSourceFiles.Count -eq 0) {
    throw "Keine C#-Quelldateien im Erfassungsordner gefunden: $captureSourceDirectory"
}

$sourceFiles = Get-ProjectCompileSourceFiles -ProjectFilePath $projectFile -ProjectRoot $root
if (-not $sourceFiles -or $sourceFiles.Count -eq 0) {
    throw "Keine C#-Quelldateien in '$projectFile' gefunden."
}

Test-DisplayModeAssets -DisplayModeAssetsDirectoryPath $displayModeAssetsSourceDirectory

$skinMetadataList = @()
if (Test-Path $skinsSourceDirectory) {
    $skinMetadataList = Test-AllSkinDirectories -SkinsDirectoryPath $skinsSourceDirectory
}

& $compiler `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /win32icon:$iconFile `
    /win32manifest:$manifestFile `
    /out:$stagedOutputFile `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Build fehlgeschlagen."
}

Publish-BuiltExecutable -StagedPath $stagedOutputFile -OutputPath $outputFile -FallbackPath $fallbackOutputFile

$traceEventDll = Join-Path $traceEventLibraryDirectory "Microsoft.Diagnostics.Tracing.TraceEvent.dll"
$fastSerializationDll = Join-Path $traceEventLibraryDirectory "Microsoft.Diagnostics.FastSerialization.dll"

& $compiler `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /win32icon:$iconFile `
    /win32manifest:$manifestFile `
    /out:$captureStagedOutputFile `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Management.dll `
    /reference:$traceEventDll `
    /reference:$fastSerializationDll `
    $captureSourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "Build des Erfassungsprozesses fehlgeschlagen."
}

Publish-BuiltExecutable -StagedPath $captureStagedOutputFile -OutputPath $captureOutputFile -FallbackPath $captureFallbackOutputFile

foreach ($captureLibraryFile in $captureLibraryFiles) {
    Copy-Item (Join-Path $traceEventLibraryDirectory $captureLibraryFile) (Join-Path $outputDir $captureLibraryFile) -Force
}

Copy-Item $configSourceFile $configOutputFile -Force
Copy-Item $languageSourceFile $languageOutputFile -Force
Copy-Item $manualSourceFile $manualOutputFile -Force
Copy-Item $readmeSourceFile $readmeOutputFile -Force
if ($skinMetadataList -and $skinMetadataList.Count -gt 0) {
    Copy-SkinDirectoriesToOutput -SkinMetadataList $skinMetadataList -OutputDirectoryPath $skinsOutputDirectory
}
if (Test-Path $displayModeAssetsSourceDirectory) {
    if (Test-Path $displayModeAssetsOutputDirectory) {
        Remove-Item $displayModeAssetsOutputDirectory -Recurse -Force
    }

    Copy-Item $displayModeAssetsSourceDirectory $displayModeAssetsOutputDirectory -Recurse -Force
}

foreach ($menuAssetFile in $menuAssetFiles) {
    $menuAssetSourceFile = Join-Path $root $menuAssetFile
    $menuAssetOutputFile = Join-Path $outputDir $menuAssetFile
    if (Test-Path $menuAssetSourceFile) {
        Copy-Item $menuAssetSourceFile $menuAssetOutputFile -Force
    }
}

Write-Host ""
Write-Host "Fertig:" $outputFile
