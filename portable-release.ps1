param(
    [string]$OutputRoot
)

$ErrorActionPreference = 'Stop'

$projectRoot = $PSScriptRoot
$distDir = Join-Path $projectRoot 'dist'
$stageRoot = Join-Path $projectRoot '_portable_release'
$stageDir = Join-Path $stageRoot 'TrafficView'
$stageWithDefaultsRoot = Join-Path $stageRoot 'standard'
$stageWithDefaultsDir = Join-Path $stageWithDefaultsRoot 'TrafficView'
$sourceDirectoryPath = Join-Path $projectRoot 'src'
$settingsFileName = 'TrafficView.settings.ini'
$settingsBackupFileName = 'TrafficView.settings.ini_'

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path (Split-Path -Parent $projectRoot) '01_Ausgabe'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

. (Join-Path $projectRoot "ReleaseCommon.ps1")



$projectRoot = Get-FullPath -Path $projectRoot
$distDir = Get-FullPath -Path $distDir
$stageRoot = Get-FullPath -Path $stageRoot
$stageDir = Get-FullPath -Path $stageDir
$stageWithDefaultsRoot = Get-FullPath -Path $stageWithDefaultsRoot
$stageWithDefaultsDir = Get-FullPath -Path $stageWithDefaultsDir
$sourceDirectoryPath = Get-FullPath -Path $sourceDirectoryPath
$OutputRoot = Get-FullPath -Path $OutputRoot

Assert-PathIsInside -ParentPath $projectRoot -ChildPath $stageRoot -Description 'Portable-Staging-Ordner'
Assert-PathIsInside -ParentPath $stageRoot -ChildPath $stageDir -Description 'Portable-Stufe'
Assert-PathIsInside -ParentPath $stageRoot -ChildPath $stageWithDefaultsRoot -Description 'Portable-Standard-Staging-Ordner'
Assert-PathIsInside -ParentPath $stageWithDefaultsRoot -ChildPath $stageWithDefaultsDir -Description 'Portable-Standard-Stufe'

if (-not (Test-Path $distDir)) {
    throw "Dist-Ordner nicht gefunden: $distDir"
}

if (-not (Test-Path $sourceDirectoryPath)) {
    throw "Quellcodeordner nicht gefunden: $sourceDirectoryPath"
}






$version = Get-TrafficViewAssemblyVersion -SourceDirectory $sourceDirectoryPath
$zipPath = Join-Path $OutputRoot ("TrafficView_Portable_{0}.zip" -f $version)
$defaultsZipPath = Join-Path $OutputRoot ("TrafficView_Portable_{0}_Standard.zip" -f $version)

Assert-PathIsInside -ParentPath $OutputRoot -ChildPath $zipPath -Description 'Portable-ZIP'
Assert-PathIsInside -ParentPath $OutputRoot -ChildPath $defaultsZipPath -Description 'Portable-Standard-ZIP'

function Get-DefaultSettingsLines {
    return @(
        'AdapterId=',
        'AdapterName=',
        'CalibrationPeakBytesPerSecond=0',
        'CalibrationDownloadPeakBytesPerSecond=0',
        'CalibrationUploadPeakBytesPerSecond=0',
        'InitialCalibrationPromptHandled=0',
        'InitialLanguagePromptHandled=0',
        'TransparencyPercent=0',
        'LanguageCode=de',
        'HasSavedPopupLocation=0',
        'PopupLocationX=0',
        'PopupLocationY=0',
        'PopupScalePercent=100',
        'PanelSkinId=08',
        'PopupDisplayMode=Standard',
        'PopupSectionMode=Both',
        'TaskbarPopupSectionMode=RightOnly',
        'RotatingMeterGlossEnabled=1',
        'ActivityBorderGlowEnabled=0',
        'TaskbarIntegrationEnabled=0'
    )
}

function Remove-PortableNoise {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TargetDirectory
    )

    $excludedFiles = @(
        'Verbrauch.txt',
        'Verbrauch.txt_',
        'Verbrauch.archiv.txt',
        'Verbrauch.archiv.txt_',
        'TrafficView_Code.txt',
        'TrafficView.capture.ini',
        'TrafficView.capture.ini_',
        'Verbrauch_Klassifiziert.txt',
        'Verbrauch_Klassifiziert.archiv.txt',
        $settingsBackupFileName,
        $settingsFileName
    )

    foreach ($name in $excludedFiles) {
        Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -File -Filter $name -ErrorAction SilentlyContinue | ForEach-Object {
            Remove-Item -LiteralPath $_.FullName -Force
        }
    }

    $excludedFilePatterns = @(
        '*.bak',
        '*.bak_*',
        '*.bak-*',
        '*.backup',
        '*.build_backup',
        '*.new.exe',
        '*.old',
        '*.tmp',
        '*~',
        'TrafficView.exitwarnung.txt',
        'Verbrauch.notgespeichert*'
    )

    foreach ($pattern in $excludedFilePatterns) {
        Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -File -Filter $pattern -ErrorAction SilentlyContinue | ForEach-Object {
            Remove-Item -LiteralPath $_.FullName -Force
        }
    }

    $legacyRootFiles = @(
        'TrafficView.panel.png',
        'TrafficView.panel.90.png',
        'TrafficView.panel.110.png',
        'TrafficView.panel.125.png',
        'TrafficView.panel.150.png',
        'TrafficView.center_core.png'
    )

    foreach ($name in $legacyRootFiles) {
        $legacyRootFile = Join-Path $TargetDirectory $name
        if (Test-Path -LiteralPath $legacyRootFile) {
            Remove-Item -LiteralPath $legacyRootFile -Force
        }
    }

    Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -File -Filter 'Verbrauch.archiv.*.txt.gz' -ErrorAction SilentlyContinue | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Force
    }

    Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -File -Filter '*.lnk' -ErrorAction SilentlyContinue | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Force
    }

    $excludedDirectories = @(
        (Join-Path $TargetDirectory 'TrafficView'),
        (Join-Path $TargetDirectory 'Logs'),
        (Join-Path $TargetDirectory 'Skins')
    )

    foreach ($path in $excludedDirectories) {
        if (Test-Path $path) {
            Remove-Item -LiteralPath $path -Recurse -Force
        }
    }

    Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -Directory -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -eq '__pycache__' -or $_.Name -eq '.delete'
    } | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Recurse -Force
    }

    Get-ChildItem -LiteralPath $TargetDirectory -Recurse -Force -File -ErrorAction SilentlyContinue | Where-Object {
        $_.Extension -in '.py', '.pyc'
    } | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Force
    }
}

function New-PortableStageFromDist {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TargetDirectory
    )

    New-Item -ItemType Directory -Force -Path $TargetDirectory | Out-Null

    Get-ChildItem -LiteralPath $distDir -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $TargetDirectory -Recurse -Force
    }

    Remove-PortableNoise -TargetDirectory $TargetDirectory
}

function Test-PortableStage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TargetDirectory,

        [switch]$AllowDefaultSettings
    )

    $requiredPaths = @(
        'release-manifest.json',
        'TrafficView.exe',
        'TrafficView.exe.config',
        'TrafficView.Capture.exe',
        'Microsoft.Diagnostics.Tracing.TraceEvent.dll',
        'Microsoft.Diagnostics.FastSerialization.dll',
        'OSExtensions.dll',
        'LICENSE-perfview.txt',
        'TrafficView.languages.ini',
        'TrafficView.portable',
        'Manual.txt',
        'README.md',
        'LOLO-SOFT_00_SW.png',
        'DisplayModeAssets\Simple\TrafficView.panel.png',
        'DisplayModeAssets\Simple\TrafficView.panel.90.png',
        'DisplayModeAssets\Simple\TrafficView.panel.110.png',
        'DisplayModeAssets\Simple\TrafficView.panel.125.png',
        'DisplayModeAssets\Simple\TrafficView.panel.150.png',
        'DisplayModeAssets\Simple\TrafficView.center_core.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.panel.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.panel.90.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.panel.110.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.panel.125.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.panel.150.png',
        'DisplayModeAssets\SimpleBlue\TrafficView.center_core.png'
    )

    foreach ($relativePath in $requiredPaths) {
        $requiredPath = Join-Path $TargetDirectory $relativePath
        if (-not (Test-Path -LiteralPath $requiredPath)) {
            throw "Pflichtdatei fehlt in der Portable-Stufe: $requiredPath"
        }
    }

    $skinDirectory = Join-Path $TargetDirectory 'Skins'
    if (Test-Path -LiteralPath $skinDirectory) {
        throw "Veralteter Skins-Ordner darf nicht in die Portable-Stufe: $skinDirectory"
    }

    $forbiddenFiles = Get-ChildItem -LiteralPath $TargetDirectory -Recurse -File -Force | Where-Object {
        $_.Name -eq $settingsBackupFileName -or
        $_.Name -eq 'TrafficView_Code.txt' -or
        $_.Name -eq 'TrafficView.new.exe' -or
        $_.Name -eq 'TrafficView.log' -or
        $_.Name -like 'Verbrauch*.txt' -or
        $_.Name -like 'Verbrauch*.txt_' -or
        $_.Name -like 'Verbrauch*.txt.gz' -or
        $_.Name -like 'Verbrauch*.meta' -or
        $_.Name -like '*.build_backup' -or
        $_.Name -eq 'TrafficView.exitwarnung.txt' -or
        ((-not $AllowDefaultSettings) -and $_.Name -eq $settingsFileName)
    }

    if ($forbiddenFiles) {
        $forbiddenList = ($forbiddenFiles | ForEach-Object { $_.FullName }) -join [Environment]::NewLine
        throw "Private oder veraltete Dateien duerfen nicht in die Portable-Stufe:$([Environment]::NewLine)$forbiddenList"
    }
}

New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null

if (Test-Path $stageRoot) {
    Remove-Item -LiteralPath $stageRoot -Recurse -Force
}

function Test-LegacyZipEntryIsForbidden {
    param(
        [Parameter(Mandatory = $true)]
        [string]$EntryName,

        [switch]$AllowDefaultSettings
    )

    $normalizedEntryName = ConvertTo-ZipPath -Path $EntryName
    $leafName = ($normalizedEntryName -split '/')[-1]

    return (
        $normalizedEntryName -match '(^|/)Skins(/|$)' -or
        ((-not $AllowDefaultSettings) -and $leafName -eq 'TrafficView.settings.ini') -or
        $leafName -eq 'TrafficView.settings.ini_' -or
        $leafName -eq 'TrafficView.log' -or
        $leafName -like 'Verbrauch*.txt' -or
        $leafName -like 'Verbrauch*.txt_' -or
        $leafName -like 'Verbrauch*.txt.gz' -or
        $leafName -like 'Verbrauch*.meta' -or
        $leafName -like '*.build_backup' -or
        $leafName -eq 'TrafficView.exitwarnung.txt'
    )
}

function Test-LegacyZipContents {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ZipPath,

        [switch]$AllowDefaultSettings
    )

    if (-not (Test-Path -LiteralPath $ZipPath)) {
        throw "Portable-ZIP wurde nicht erstellt: $ZipPath"
    }

    $zipArchive = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        $entryNames = @($zipArchive.Entries | ForEach-Object { ConvertTo-ZipPath -Path $_.FullName })

        foreach ($requiredPath in @('release-manifest.json', 'TrafficView.exe', 'TrafficView.languages.ini')) {
            $hasEntry = @($entryNames | Where-Object {
                $_ -eq $requiredPath -or $_.EndsWith("/$requiredPath", [System.StringComparison]::OrdinalIgnoreCase)
            }).Count -gt 0

            if (-not $hasEntry) {
                throw "Pflichtdatei fehlt im Portable-ZIP: $requiredPath"
            }
        }

        $forbiddenEntries = @($entryNames | Where-Object {
            Test-LegacyZipEntryIsForbidden -EntryName $_ -AllowDefaultSettings:$AllowDefaultSettings
        })

        if ($forbiddenEntries.Count -gt 0) {
            throw "Private oder veraltete Dateien im Portable-ZIP gefunden: $($forbiddenEntries -join ', ')"
        }
    }
    finally {
        $zipArchive.Dispose()
    }
}

function Publish-TempZipSet {
    param(
        [Parameter(Mandatory = $true)]
        [object[]]$Entries
    )

    $published = New-Object System.Collections.Generic.List[object]

    try {
        foreach ($entry in $Entries) {
            $previousPath = $entry.Target + '.vorher-' + [Guid]::NewGuid().ToString('N')
            $previousMoved = $false
            if (Test-Path -LiteralPath $entry.Target) {
                Move-Item -LiteralPath $entry.Target -Destination $previousPath -Force
                $previousMoved = $true
            }

            $published.Add([pscustomobject]@{
                Target        = $entry.Target
                Temp          = $entry.Temp
                Previous      = $previousPath
                PreviousMoved = $previousMoved
                Placed        = $false
            })
        }

        foreach ($entry in $published) {
            Move-Item -LiteralPath $entry.Temp -Destination $entry.Target
            $entry.Placed = $true
        }
    }
    catch {
        for ($i = $published.Count - 1; $i -ge 0; $i--) {
            $entry = $published[$i]
            if ($entry.Placed -and (Test-Path -LiteralPath $entry.Target)) {
                Remove-Item -LiteralPath $entry.Target -Force -ErrorAction SilentlyContinue
            }

            if ($entry.PreviousMoved -and (Test-Path -LiteralPath $entry.Previous)) {
                Move-Item -LiteralPath $entry.Previous -Destination $entry.Target -Force
            }
        }

        throw
    }

    foreach ($entry in $published) {
        if ($entry.PreviousMoved -and (Test-Path -LiteralPath $entry.Previous)) {
            Remove-Item -LiteralPath $entry.Previous -Force -ErrorAction SilentlyContinue
        }
    }
}

try {
    New-PortableStageFromDist -TargetDirectory $stageDir
    New-ReleaseManifest -ReleaseDirectory $stageDir -Version $version -ProjectRoot $projectRoot
    Test-PortableStage -TargetDirectory $stageDir
    Copy-Item -LiteralPath $stageDir -Destination $stageWithDefaultsDir -Recurse -Force
    Set-Content -LiteralPath (Join-Path $stageWithDefaultsDir $settingsFileName) -Value (Get-DefaultSettingsLines) -Encoding ASCII
    New-ReleaseManifest -ReleaseDirectory $stageWithDefaultsDir -Version $version -ProjectRoot $projectRoot
    Test-PortableStage -TargetDirectory $stageWithDefaultsDir -AllowDefaultSettings

    $tempZipPath = $zipPath + '.tmp-' + [Guid]::NewGuid().ToString('N') + '.zip'
    $tempDefaultsZipPath = $defaultsZipPath + '.tmp-' + [Guid]::NewGuid().ToString('N') + '.zip'

    try {
        Compress-Archive -LiteralPath $stageDir -DestinationPath $tempZipPath -CompressionLevel Optimal
        Compress-Archive -LiteralPath $stageWithDefaultsDir -DestinationPath $tempDefaultsZipPath -CompressionLevel Optimal

        Test-LegacyZipContents -ZipPath $tempZipPath
        Test-LegacyZipContents -ZipPath $tempDefaultsZipPath -AllowDefaultSettings

        Publish-TempZipSet -Entries @(
            [pscustomobject]@{ Temp = $tempZipPath; Target = $zipPath },
            [pscustomobject]@{ Temp = $tempDefaultsZipPath; Target = $defaultsZipPath }
        )
    }
    finally {
        if (Test-Path -LiteralPath $tempZipPath) {
            Remove-Item -LiteralPath $tempZipPath -Force -ErrorAction SilentlyContinue
        }

        if (Test-Path -LiteralPath $tempDefaultsZipPath) {
            Remove-Item -LiteralPath $tempDefaultsZipPath -Force -ErrorAction SilentlyContinue
        }
    }
}
finally {
    if (Test-Path $stageRoot) {
        Remove-Item -LiteralPath $stageRoot -Recurse -Force
    }
}

Write-Host ''
Write-Host "Portable-Paket fertig: $zipPath"
Write-Host "Portable-Paket mit Standard-Einstellungen fertig: $defaultsZipPath"


