$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.IO.Compression.FileSystem

# Regressionstests fuer das Paket P-02 (Release- und Build-Sicherheit).
# Alle Szenarien laufen in isolierten Sandbox-Ordnern unter %TEMP%.

$repoRoot = Split-Path -Parent $PSScriptRoot
$tempRoot = Join-Path $env:TEMP ("TrafficViewReleaseSafety_" + [Guid]::NewGuid().ToString("N"))

function Copy-RepoItem {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RelativePath,

        [Parameter(Mandatory = $true)]
        [string]$TargetRoot
    )

    $sourcePath = Join-Path $repoRoot $RelativePath
    $targetPath = Join-Path $TargetRoot $RelativePath

    if (-not (Test-Path -LiteralPath $sourcePath)) {
        throw "Sandbox-Vorlage fehlt im Repository: $sourcePath"
    }

    $targetParent = Split-Path -Parent $targetPath
    if (-not (Test-Path -LiteralPath $targetParent)) {
        New-Item -ItemType Directory -Force -Path $targetParent | Out-Null
    }

    Copy-Item -LiteralPath $sourcePath -Destination $targetPath -Recurse -Force
}

function New-ReleaseSandbox {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TargetRoot
    )

    New-Item -ItemType Directory -Force -Path $TargetRoot | Out-Null
    Copy-RepoItem -RelativePath "Create-PortableRelease.ps1" -TargetRoot $TargetRoot
    Copy-RepoItem -RelativePath "portable-release.ps1" -TargetRoot $TargetRoot
    Copy-RepoItem -RelativePath "ReleaseCommon.ps1" -TargetRoot $TargetRoot
    Copy-RepoItem -RelativePath "README.md" -TargetRoot $TargetRoot
    Copy-RepoItem -RelativePath "src\AssemblyInfo.cs" -TargetRoot $TargetRoot
    Copy-RepoItem -RelativePath "Capture\AssemblyInfo.cs" -TargetRoot $TargetRoot

    $distTarget = Join-Path $TargetRoot "dist"
    New-Item -ItemType Directory -Force -Path $distTarget | Out-Null

    foreach ($relativePath in @(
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
        "LOLO-SOFT_00_SW.png"
    )) {
        Copy-Item -LiteralPath (Join-Path $repoRoot ("dist\" + $relativePath)) -Destination (Join-Path $distTarget $relativePath) -Force
    }

    Copy-Item -LiteralPath (Join-Path $repoRoot "dist\DisplayModeAssets") -Destination (Join-Path $distTarget "DisplayModeAssets") -Recurse -Force
}

function Invoke-ScriptProcess {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ScriptPath,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments,

        [Parameter(Mandatory = $true)]
        [string]$OutputPrefix
    )

    $argumentList = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $ScriptPath) + $Arguments
    $process = Start-Process -FilePath "powershell" -ArgumentList $argumentList -Wait -PassThru -NoNewWindow `
        -RedirectStandardOutput "${OutputPrefix}.out" -RedirectStandardError "${OutputPrefix}.err"

    return $process.ExitCode
}

function Get-ZipEntryNames {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ZipPath
    )

    $archive = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        return @($archive.Entries | ForEach-Object { ($_.FullName -replace "\\", "/") })
    }
    finally {
        $archive.Dispose()
    }
}

try {
    # --- Gruppe A: atomare Release-Erstellung -------------------------------------------
    $sandbox = Join-Path $tempRoot "atomic"
    $outputRoot = Join-Path $tempRoot "atomic-out"
    $releaseName = "TrafficView_Portable_Atomic"
    New-ReleaseSandbox -TargetRoot $sandbox

    $releaseScript = Join-Path $sandbox "Create-PortableRelease.ps1"
    $zipPath = Join-Path $outputRoot ($releaseName + ".zip")
    $releaseDirectory = Join-Path $outputRoot $releaseName

    $exitCode = Invoke-ScriptProcess -ScriptPath $releaseScript -OutputPrefix (Join-Path $tempRoot "atomic-initial") -Arguments @(
        "-SkipBuild", "-SkipTests", "-OutputRoot", $outputRoot, "-ReleaseName", $releaseName
    )
    if ($exitCode -ne 0) {
        throw "Erster Release-Lauf ist fehlgeschlagen."
    }

    if (-not (Test-Path -LiteralPath $zipPath)) {
        throw "Erster Release-Lauf hat kein ZIP erzeugt."
    }

    $originalZipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash

    # A1: Paketierungsfehler (Pflichtdatei fehlt) darf das vorhandene Paket nicht antasten.
    $missingAsset = Join-Path $sandbox "dist\LOLO-SOFT_00_SW.png"
    Remove-Item -LiteralPath $missingAsset -Force

    $exitCode = Invoke-ScriptProcess -ScriptPath $releaseScript -OutputPrefix (Join-Path $tempRoot "atomic-missing") -Arguments @(
        "-SkipBuild", "-SkipTests", "-OutputRoot", $outputRoot, "-ReleaseName", $releaseName
    )
    if ($exitCode -eq 0) {
        throw "Release-Lauf ohne Pflichtdatei darf nicht erfolgreich sein."
    }

    $hashAfterFailure = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    if ($hashAfterFailure -ne $originalZipHash) {
        throw "Vorhandenes Release-ZIP wurde nach einem Paketierungsfehler veraendert."
    }

    if (-not (Test-Path -LiteralPath (Join-Path $releaseDirectory "release-manifest.json"))) {
        throw "Vorhandenes Release-Verzeichnis wurde nach einem Paketierungsfehler beschaedigt."
    }

    if (@(Get-ChildItem -LiteralPath $outputRoot -Directory -Filter ".staging-*").Count -gt 0) {
        throw "Staging-Ordner wurde nach einem Fehlschlag nicht aufgeraeumt."
    }

    Copy-Item -LiteralPath (Join-Path $repoRoot "dist\LOLO-SOFT_00_SW.png") -Destination $missingAsset -Force

    # A2: Fehler in der Veroeffentlichungsphase (gesperrtes ZIP) muss zurueckrollen.
    $lockStream = $null
    try {
        $lockStream = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)

        $exitCode = Invoke-ScriptProcess -ScriptPath $releaseScript -OutputPrefix (Join-Path $tempRoot "atomic-locked") -Arguments @(
            "-SkipBuild", "-SkipTests", "-OutputRoot", $outputRoot, "-ReleaseName", $releaseName
        )
    }
    finally {
        if ($lockStream -ne $null) {
            $lockStream.Dispose()
        }
    }

    if ($exitCode -eq 0) {
        throw "Release-Lauf mit gesperrtem Ziel-ZIP darf nicht erfolgreich sein."
    }

    $hashAfterLock = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    if ($hashAfterLock -ne $originalZipHash) {
        throw "Vorhandenes Release-ZIP wurde nach einem Veroeffentlichungsfehler nicht wiederhergestellt."
    }

    if (-not (Test-Path -LiteralPath (Join-Path $releaseDirectory "release-manifest.json"))) {
        throw "Release-Verzeichnis wurde nach einem Veroeffentlichungsfehler nicht wiederhergestellt."
    }

    Write-Host "OK  atomare Release-Erstellung: Altpaket bleibt bei Fehlern intakt"

    # A3: Ohne -SkipTests muss der Release-Lauf den vollstaendigen Testlauf verlangen.
    $noTestsPrefix = Join-Path $tempRoot "atomic-notests"
    $exitCode = Invoke-ScriptProcess -ScriptPath $releaseScript -OutputPrefix $noTestsPrefix -Arguments @(
        "-SkipBuild", "-OutputRoot", $outputRoot, "-ReleaseName", ($releaseName + "_NoTests")
    )
    if ($exitCode -eq 0) {
        throw "Release-Lauf ohne -SkipTests darf ohne Testlauf nicht erfolgreich sein."
    }

    $noTestsError = Get-Content -LiteralPath "${noTestsPrefix}.err" -Raw
    if ($noTestsError.IndexOf("Testskript nicht gefunden", [System.StringComparison]::Ordinal) -lt 0) {
        throw "Release-Lauf ohne -SkipTests hat den Testlauf nicht angefordert: $noTestsError"
    }

    # --- Gruppe B: Datenschutz (Legacy-Paketierung) --------------------------------------
    $privacySandbox = Join-Path $tempRoot "privacy"
    $privacyOutput = Join-Path $tempRoot "privacy-out"
    New-ReleaseSandbox -TargetRoot $privacySandbox

    $privacyDist = Join-Path $privacySandbox "dist"
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.txt") -Value "usage" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.notgespeichert.txt") -Value "rescue" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.notgespeichert.abc123.txt") -Value "rescue2" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.notgespeichert.txt.meta") -Value "meta" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.notgespeichert.abc123.txt.meta") -Value "meta2" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "Verbrauch.archiv.2026-05.txt.gz") -Value "gz" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "TrafficView.settings.ini.build_backup") -Value "backup" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $privacyDist "TrafficView.exitwarnung.txt") -Value "warnung" -Encoding ASCII

    $exitCode = Invoke-ScriptProcess -ScriptPath (Join-Path $privacySandbox "portable-release.ps1") -OutputPrefix (Join-Path $tempRoot "privacy-run") -Arguments @(
        "-OutputRoot", $privacyOutput
    )
    if ($exitCode -ne 0) {
        throw "Legacy-Release-Lauf mit Rettungsdateien ist fehlgeschlagen."
    }

    $versionMatch = Select-String -LiteralPath (Join-Path $privacySandbox "src\AssemblyInfo.cs") `
        -Pattern 'AssemblyVersion\("(?<Version>\d+\.\d+\.\d+)\.\d+"\)' | Select-Object -First 1
    $version = $versionMatch.Matches[0].Groups["Version"].Value

    $legacyZips = @(
        (Join-Path $privacyOutput ("TrafficView_Portable_{0}.zip" -f $version)),
        (Join-Path $privacyOutput ("TrafficView_Portable_{0}_Standard.zip" -f $version))
    )

    foreach ($legacyZip in $legacyZips) {
        if (-not (Test-Path -LiteralPath $legacyZip)) {
            throw "Legacy-Release-ZIP fehlt: $legacyZip"
        }

        $entries = Get-ZipEntryNames -ZipPath $legacyZip
        $forbidden = @($entries | Where-Object {
            $_ -match "Verbrauch\.notgespeichert" -or $_ -like "*.meta" -or $_ -match "(^|/)Verbrauch" -or $_ -like "*.build_backup" -or $_ -like "*exitwarnung*"
        })

        if ($forbidden.Count -gt 0) {
            throw "Private Nutzerdaten im Legacy-ZIP '$legacyZip': $($forbidden -join ', ')"
        }

        foreach ($required in @("release-manifest.json", "TrafficView.exe")) {
            if (-not @($entries | Where-Object { $_ -eq $required -or $_.EndsWith("/$required", [System.StringComparison]::OrdinalIgnoreCase) }).Count) {
                throw "Pflichtdatei fehlt im Legacy-ZIP: $required"
            }
        }
    }

    Write-Host "OK  Datenschutz: keine Rettungsdateien oder Metadaten in Release-ZIPs"

    # --- Gruppe C: Ausgabepfade und Versionspflege ---------------------------------------
    $legacyText = Get-Content -LiteralPath (Join-Path $repoRoot "portable-release.ps1") -Raw
    if ($legacyText.IndexOf("'01_Ausgabe'", [System.StringComparison]::Ordinal) -lt 0) {
        throw "portable-release.ps1 nutzt nicht das einheitliche Ausgabeziel 01_Ausgabe."
    }

    $modernText = Get-Content -LiteralPath (Join-Path $repoRoot "Create-PortableRelease.ps1") -Raw
    if ($modernText.IndexOf('"01_Ausgabe"', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Create-PortableRelease.ps1 nutzt nicht das einheitliche Ausgabeziel 01_Ausgabe."
    }

    $bumpSandbox = Join-Path $tempRoot "bump"
    New-Item -ItemType Directory -Force -Path (Join-Path $bumpSandbox "src") | Out-Null
    New-Item -ItemType Directory -Force -Path (Join-Path $bumpSandbox "dist") | Out-Null
    Copy-RepoItem -RelativePath "Bump-Version.ps1" -TargetRoot $bumpSandbox
    Copy-RepoItem -RelativePath "README.md" -TargetRoot $bumpSandbox
    Copy-RepoItem -RelativePath "README_EN.md" -TargetRoot $bumpSandbox
    Copy-RepoItem -RelativePath "Manual.txt" -TargetRoot $bumpSandbox
    Copy-RepoItem -RelativePath "src\AssemblyInfo.cs" -TargetRoot $bumpSandbox
    Copy-RepoItem -RelativePath "Manual.txt" -TargetRoot $bumpSandbox
    Copy-Item -LiteralPath (Join-Path $repoRoot "README.md") -Destination (Join-Path $bumpSandbox "dist\README.md") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot "Manual.txt") -Destination (Join-Path $bumpSandbox "dist\Manual.txt") -Force

    $exitCode = Invoke-ScriptProcess -ScriptPath (Join-Path $bumpSandbox "Bump-Version.ps1") -OutputPrefix (Join-Path $tempRoot "bump-run") -Arguments @(
        "-Version", "9.9.9", "-AllowDirtyWorkingTree"
    )
    if ($exitCode -ne 0) {
        throw "Bump-Version.ps1 ist fehlgeschlagen."
    }

    $expectedChecks = @(
        @{ Path = (Join-Path $bumpSandbox "src\AssemblyInfo.cs"); Pattern = 'AssemblyVersion\("9\.9\.9\.0"\)' },
        @{ Path = (Join-Path $bumpSandbox "README.md"); Pattern = '(?m)^# TrafficView 9\.9\.9\s*$' },
        @{ Path = (Join-Path $bumpSandbox "README.md"); Pattern = 'TrafficView_Portable_9\.9\.9' },
        @{ Path = (Join-Path $bumpSandbox "README.md"); Pattern = '-Version 9\.9\.9' },
        @{ Path = (Join-Path $bumpSandbox "README_EN.md"); Pattern = '(?m)^# TrafficView 9\.9\.9\s*$' },
        @{ Path = (Join-Path $bumpSandbox "Manual.txt"); Pattern = '(?m)^TrafficView 9\.9\.9' },
        @{ Path = (Join-Path $bumpSandbox "dist\README.md"); Pattern = '(?m)^# TrafficView 9\.9\.9\s*$' },
        @{ Path = (Join-Path $bumpSandbox "dist\Manual.txt"); Pattern = '(?m)^TrafficView 9\.9\.9' }
    )

    foreach ($check in $expectedChecks) {
        $text = [System.IO.File]::ReadAllText($check.Path)
        if (-not [regex]::IsMatch($text, $check.Pattern)) {
            throw "Versionsupdate fehlt in $($check.Path) fuer Muster $($check.Pattern)"
        }
    }

    $staleChecks = @(
        @{ Path = (Join-Path $bumpSandbox "README.md"); Pattern = '(?m)^# TrafficView 1\.4\.40\s*$' },
        @{ Path = (Join-Path $bumpSandbox "README.md"); Pattern = 'TrafficView_Portable_1\.4\.40' },
        @{ Path = (Join-Path $bumpSandbox "Manual.txt"); Pattern = '(?m)^TrafficView 1\.4\.40' }
    )

    foreach ($check in $staleChecks) {
        $text = [System.IO.File]::ReadAllText($check.Path)
        if ([regex]::IsMatch($text, $check.Pattern)) {
            throw "Alte Version steht noch in $($check.Path) fuer Muster $($check.Pattern)"
        }
    }

    $manualBytes = [System.IO.File]::ReadAllBytes((Join-Path $bumpSandbox "Manual.txt"))
    if (-not ($manualBytes.Length -ge 3 -and $manualBytes[0] -eq 0xEF -and $manualBytes[1] -eq 0xBB -and $manualBytes[2] -eq 0xBF)) {
        throw "Bump-Version.ps1 hat das BOM von Manual.txt entfernt."
    }

    Write-Host "OK  Versionspflege: AssemblyInfo, READMEs, Manual und Verteilkopien konsistent"

    # --- Gruppe F: vollstaendiger Rollback beider Legacy-ZIPs ---------------------------
    $rollbackSandbox = Join-Path $tempRoot "rollback"
    $rollbackOutput = Join-Path $tempRoot "rollback-out"
    New-ReleaseSandbox -TargetRoot $rollbackSandbox

    $exitCode = Invoke-ScriptProcess -ScriptPath (Join-Path $rollbackSandbox "portable-release.ps1") -OutputPrefix (Join-Path $tempRoot "rollback-first") -Arguments @(
        "-OutputRoot", $rollbackOutput
    )
    if ($exitCode -ne 0) {
        throw "Erster Legacy-Release-Lauf fuer den Rollback-Test ist fehlgeschlagen."
    }

    $versionMatch = Select-String -LiteralPath (Join-Path $rollbackSandbox "src\AssemblyInfo.cs") `
        -Pattern 'AssemblyVersion\("(?<Version>\d+\.\d+\.\d+)\.\d+"\)' | Select-Object -First 1
    $version = $versionMatch.Matches[0].Groups["Version"].Value

    $firstZip = Join-Path $rollbackOutput ("TrafficView_Portable_{0}.zip" -f $version)
    $secondZip = Join-Path $rollbackOutput ("TrafficView_Portable_{0}_Standard.zip" -f $version)

    foreach ($zip in @($firstZip, $secondZip)) {
        if (-not (Test-Path -LiteralPath $zip)) {
            throw "Legacy-ZIP fuer den Rollback-Test fehlt: $zip"
        }
    }

    $firstHash = (Get-FileHash -LiteralPath $firstZip -Algorithm SHA256).Hash
    $secondHash = (Get-FileHash -LiteralPath $secondZip -Algorithm SHA256).Hash

    # Inhalt aendern, damit ein erfolgreicher zweiter Lauf andere ZIPs erzeugen wuerde.
    Set-Content -LiteralPath (Join-Path $rollbackSandbox "dist\Manual.txt") -Value "Rollback-Test" -Encoding UTF8

    $lock = [System.IO.File]::Open($secondZip, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    try {
        $exitCode = Invoke-ScriptProcess -ScriptPath (Join-Path $rollbackSandbox "portable-release.ps1") -OutputPrefix (Join-Path $tempRoot "rollback-second") -Arguments @(
            "-OutputRoot", $rollbackOutput
        )
    }
    finally {
        $lock.Close()
        $lock.Dispose()
    }

    if ($exitCode -eq 0) {
        throw "Der zweite Legacy-Release-Lauf haette am gesperrten ZIP scheitern muessen."
    }

    $firstHashAfter = (Get-FileHash -LiteralPath $firstZip -Algorithm SHA256).Hash
    $secondHashAfter = (Get-FileHash -LiteralPath $secondZip -Algorithm SHA256).Hash
    if ($firstHashAfter -ne $firstHash -or $secondHashAfter -ne $secondHash) {
        throw "Rollback unvollstaendig: mindestens ein Legacy-ZIP wurde trotz Fehler ersetzt."
    }

    if (@(Get-ChildItem -LiteralPath $rollbackOutput -Filter "*.vorher-*" -Force).Count -gt 0) {
        throw "Rollback liess Zwischenstaende (.vorher-*) im Ausgabeordner zurueck."
    }

    Write-Host "OK  Rollback: Fehler beim zweiten ZIP laesst beide Altpakete unveraendert"
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host ""
Write-Host "Release-Sicherheits-Tests bestanden."


