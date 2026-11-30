$ErrorActionPreference = "Stop"

# Regressionstest fuer TV-FIX-001: Der Build darf Nutzerdaten im Ausgabeordner
# weder verschieben, noch loeschen, noch neu schreiben und vorhandene
# .build_backup-Sicherungen nicht ueberschreiben oder entfernen.
#
# Der Test arbeitet ausschliesslich in einer isolierten Sandbox unter %TEMP%:
# build.ps1 und die benoetigten Projektdateien werden dorthin kopiert, die
# Nutzerdaten existieren nur in der Sandbox.

$repoRoot = Split-Path -Parent $PSScriptRoot
$tempRoot = Join-Path $env:TEMP ("TrafficViewBuildUserData_" + [Guid]::NewGuid().ToString("N"))
$sandboxRoot = Join-Path $tempRoot "repo"
$sandboxDist = Join-Path $sandboxRoot "dist"
$sandboxBuildScript = Join-Path $sandboxRoot "build.ps1"
$pristineSourcePath = Join-Path $tempRoot "AppEnums.cs.pristine"
$buildLogPath = Join-Path $tempRoot "build.log"

$userDataNames = @(
    "TrafficView.settings.ini",
    "TrafficView.settings.ini_",
    "Verbrauch.txt",
    "Verbrauch.txt_",
    "Verbrauch.archiv.txt",
    "Verbrauch.archiv.txt_",
    "Verbrauch.archiv.2026-05.txt.gz"
)

function Copy-SandboxItem {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RelativePath
    )

    $sourcePath = Join-Path $repoRoot $RelativePath
    $targetPath = Join-Path $sandboxRoot $RelativePath

    if (-not (Test-Path -LiteralPath $sourcePath)) {
        throw "Sandbox-Vorlage fehlt im Repository: $sourcePath"
    }

    $targetParent = Split-Path -Parent $targetPath
    if (-not (Test-Path -LiteralPath $targetParent)) {
        New-Item -ItemType Directory -Force -Path $targetParent | Out-Null
    }

    Copy-Item -LiteralPath $sourcePath -Destination $targetPath -Recurse -Force
}

function Initialize-Sandbox {
    New-Item -ItemType Directory -Force -Path $sandboxRoot | Out-Null
    New-Item -ItemType Directory -Force -Path $sandboxDist | Out-Null
    Copy-SandboxItem "build.ps1"
    Copy-SandboxItem "SkinValidation.ps1"
    Copy-SandboxItem "TrafficView.csproj"
    Copy-SandboxItem "TrafficView.manifest"
    Copy-SandboxItem "TrafficView.ico"
    Copy-SandboxItem "TrafficView.exe.config"
    Copy-SandboxItem "TrafficView.languages.ini"
    Copy-SandboxItem "Manual.txt"
    Copy-SandboxItem "README.md"
    Copy-SandboxItem "src"
    Copy-SandboxItem "Capture"
    Copy-SandboxItem "lib"
    Copy-SandboxItem "DisplayModeAssets"

    Copy-Item -LiteralPath (Join-Path $sandboxRoot "src\AppEnums.cs") -Destination $pristineSourcePath -Force
}

function Write-UserDataFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [byte[]]$Content = @()
    )

    [System.IO.File]::WriteAllBytes((Join-Path $sandboxDist $Name), $Content)
}

function Reset-SandboxDist {
    if (Test-Path -LiteralPath $sandboxDist) {
        Remove-Item -LiteralPath $sandboxDist -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $sandboxDist | Out-Null

    # Gemischte Inhalte: CRLF, Umlaute (UTF-8 ohne BOM), reine ASCII-Daten,
    # eine bewusst leere Datei und ein binaeres komprimiertes Archiv.
    $settingsBytes = [System.Text.Encoding]::UTF8.GetBytes("AdapterId=__AUTO__`r`nLanguageCode=de`r`nNotiz=Grüße`r`n")
    $settingsBackupBytes = [System.Text.Encoding]::UTF8.GetBytes("AdapterId=__AUTO__`r`nLanguageCode=en`r`n")
    $usageBytes = [System.Text.Encoding]::UTF8.GetBytes("2026-11-25T10:00:00.0000000Z|{11111111-2222-3333-4444-555555555555}|1234|567`r`n")
    $archiveBytes = [System.Text.Encoding]::UTF8.GetBytes("2026-01-02T03:04:05.0000000Z|{11111111-2222-3333-4444-555555555555}|10|20`r`n")
    $compressedBytes = [byte[]](0x1F, 0x8B, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03, 0x41, 0x42, 0x43)

    Write-UserDataFile -Name "TrafficView.settings.ini" -Content $settingsBytes
    Write-UserDataFile -Name "TrafficView.settings.ini_" -Content $settingsBackupBytes
    Write-UserDataFile -Name "Verbrauch.txt" -Content $usageBytes
    Write-UserDataFile -Name "Verbrauch.txt_" -Content ([byte[]]@())
    Write-UserDataFile -Name "Verbrauch.archiv.txt" -Content $archiveBytes
    Write-UserDataFile -Name "Verbrauch.archiv.2026-05.txt.gz" -Content $compressedBytes
}

function Get-DistFingerprint {
    $fingerprint = @{}
    foreach ($name in $userDataNames) {
        $path = Join-Path $sandboxDist $name
        if (Test-Path -LiteralPath $path) {
            $fingerprint[$name] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        }
        else {
            $fingerprint[$name] = "<fehlt>"
        }
    }

    foreach ($backupFile in @(Get-ChildItem -LiteralPath $sandboxDist -Filter "*.build_backup" -File -Force)) {
        $fingerprint[$backupFile.Name] = (Get-FileHash -LiteralPath $backupFile.FullName -Algorithm SHA256).Hash
    }

    return $fingerprint
}

function Assert-FingerprintEqual {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Scenario,

        [Parameter(Mandatory = $true)]
        [hashtable]$Expected,

        [Parameter(Mandatory = $true)]
        [hashtable]$Actual
    )

    $problems = @()

    foreach ($name in $Expected.Keys) {
        if (-not $Actual.ContainsKey($name)) {
            $problems += "$name : vorher '$($Expected[$name])', nachher nicht vorhanden"
            continue
        }

        if ($Actual[$name] -ne $Expected[$name]) {
            $problems += "$name : SHA-256 $($Expected[$name]) -> $($Actual[$name])"
        }
    }

    foreach ($name in $Actual.Keys) {
        if (-not $Expected.ContainsKey($name)) {
            $problems += "$name : unerwartet neu angelegt ($($Actual[$name]))"
        }
    }

    if ($problems.Count -gt 0) {
        throw ("Szenario '{0}': Nutzerdaten sind nicht unveraendert:`n  {1}`nBuild-Protokoll: {2}" -f
            $Scenario, ($problems -join "`n  "), $buildLogPath)
    }
}

function Invoke-SandboxBuild {
    $stdoutPath = $buildLogPath
    $stderrPath = $buildLogPath + ".err"

    foreach ($path in @($stdoutPath, $stderrPath)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path -Force
        }
    }

    $process = Start-Process -FilePath "powershell" -ArgumentList @(
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-File",
        $sandboxBuildScript
    ) -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

    return $process.ExitCode
}

function Assert-SandboxExecutableExists {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Scenario
    )

    $sandboxExe = Join-Path $sandboxDist "TrafficView.exe"
    if (-not (Test-Path -LiteralPath $sandboxExe)) {
        throw "Szenario '$Scenario': Build hat keine TrafficView.exe erzeugt. Build-Protokoll: $buildLogPath"
    }
}

function Assert-NoBuildBackupCreated {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Scenario
    )

    $backups = @(Get-ChildItem -LiteralPath $sandboxDist -Filter "*.build_backup" -File -Force)
    if ($backups.Count -gt 0) {
        throw "Szenario '$Scenario': Build hat .build_backup-Dateien angelegt: $(($backups | ForEach-Object { $_.Name }) -join ', ')"
    }
}

try {
    Initialize-Sandbox

    # Szenario 1: erfolgreicher Build, danach ein zweiter Build (Wiederholung).
    Reset-SandboxDist
    $before = Get-DistFingerprint

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'erfolgreicher Build': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    Assert-SandboxExecutableExists -Scenario "erfolgreicher Build"
    Assert-FingerprintEqual -Scenario "erfolgreicher Build" -Expected $before -Actual (Get-DistFingerprint)
    Assert-NoBuildBackupCreated -Scenario "erfolgreicher Build"

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'wiederholter Build': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    Assert-FingerprintEqual -Scenario "wiederholter Build" -Expected $before -Actual (Get-DistFingerprint)
    Assert-NoBuildBackupCreated -Scenario "wiederholter Build"
    Write-Host "OK  erfolgreicher Build und Wiederholung: Nutzerdaten byteidentisch"

    # Szenario 2: Compilerfehler. Der Build muss scheitern, ohne Daten anzutasten.
    Reset-SandboxDist
    $before = Get-DistFingerprint

    Add-Content -LiteralPath (Join-Path $sandboxRoot "src\AppEnums.cs") -Value "dies ist kein gueltiger C#-Code" -Encoding ASCII

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -eq 0) {
        throw "Szenario 'Compilerfehler': Build haette fehlschlagen muessen."
    }

    Copy-Item -LiteralPath $pristineSourcePath -Destination (Join-Path $sandboxRoot "src\AppEnums.cs") -Force

    Assert-FingerprintEqual -Scenario "Compilerfehler" -Expected $before -Actual (Get-DistFingerprint)
    Assert-NoBuildBackupCreated -Scenario "Compilerfehler"
    Write-Host "OK  Compilerfehler: Nutzerdaten unveraendert, keine Sicherung angelegt"

    # Szenario 3: widerspruechliche Sicherung (Original und Sicherung vorhanden).
    Reset-SandboxDist
    $conflictingBackup = Join-Path $sandboxDist "Verbrauch.txt.build_backup"
    [System.IO.File]::WriteAllBytes($conflictingBackup, [System.Text.Encoding]::UTF8.GetBytes("alter-stand-der-sicherung`r`n"))
    $before = Get-DistFingerprint

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'widerspruechliche Sicherung': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    Assert-FingerprintEqual -Scenario "widerspruechliche Sicherung" -Expected $before -Actual (Get-DistFingerprint)
    Write-Host "OK  widerspruechliche Sicherung: Original und Sicherung unveraendert"

    # Szenario 4: verwaiste, nicht leere Sicherung (Original fehlt) wird zurueckgeholt,
    # die Sicherung selbst bleibt erhalten.
    Reset-SandboxDist
    Remove-Item -LiteralPath (Join-Path $sandboxDist "Verbrauch.archiv.txt") -Force
    $orphanBackup = Join-Path $sandboxDist "Verbrauch.archiv.txt.build_backup"
    [System.IO.File]::WriteAllBytes($orphanBackup, [System.Text.Encoding]::UTF8.GetBytes("geretteter-archivstand`r`n"))
    $orphanBackupHash = (Get-FileHash -LiteralPath $orphanBackup -Algorithm SHA256).Hash
    $before = Get-DistFingerprint
    $before.Remove("Verbrauch.archiv.txt")

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'verwaiste Sicherung': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    $restoredPath = Join-Path $sandboxDist "Verbrauch.archiv.txt"
    if (-not (Test-Path -LiteralPath $restoredPath)) {
        throw "Szenario 'verwaiste Sicherung': Sicherung wurde nicht wiederhergestellt."
    }

    if ((Get-FileHash -LiteralPath $restoredPath -Algorithm SHA256).Hash -ne $orphanBackupHash) {
        throw "Szenario 'verwaiste Sicherung': wiederhergestellter Inhalt weicht von der Sicherung ab."
    }

    if (-not (Test-Path -LiteralPath $orphanBackup)) {
        throw "Szenario 'verwaiste Sicherung': Sicherung wurde nach der Wiederherstellung entfernt."
    }

    if ((Get-FileHash -LiteralPath $orphanBackup -Algorithm SHA256).Hash -ne $orphanBackupHash) {
        throw "Szenario 'verwaiste Sicherung': Sicherung wurde veraendert."
    }

    $expectedAfterRestore = @{}
    foreach ($name in $before.Keys) { $expectedAfterRestore[$name] = $before[$name] }
    $expectedAfterRestore["Verbrauch.archiv.txt"] = $orphanBackupHash
    $expectedAfterRestore["Verbrauch.archiv.txt.build_backup"] = $orphanBackupHash
    Assert-FingerprintEqual -Scenario "verwaiste Sicherung" -Expected $expectedAfterRestore -Actual (Get-DistFingerprint)
    Write-Host "OK  verwaiste Sicherung: wiederhergestellt, Sicherung erhalten"

    # Szenario 5: verwaiste leere Sicherung darf keine leere Nutzerdatei erzeugen.
    Reset-SandboxDist
    Remove-Item -LiteralPath (Join-Path $sandboxDist "Verbrauch.txt_") -Force
    $emptyBackup = Join-Path $sandboxDist "Verbrauch.txt_.build_backup"
    [System.IO.File]::WriteAllBytes($emptyBackup, [byte[]]@())
    $before = Get-DistFingerprint
    $before["Verbrauch.txt_"] = "<fehlt>"

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'leere Sicherung': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    if (Test-Path -LiteralPath (Join-Path $sandboxDist "Verbrauch.txt_")) {
        throw "Szenario 'leere Sicherung': leere Sicherung wurde als Nutzerdatei angelegt."
    }

    $emptyBackupHash = (Get-FileHash -LiteralPath $emptyBackup -Algorithm SHA256).Hash
    Assert-FingerprintEqual -Scenario "leere Sicherung" -Expected $before -Actual (Get-DistFingerprint)
    Write-Host "OK  leere Sicherung: nicht wiederhergestellt, Sicherung erhalten"

    # Szenario 6: gesperrte Nutzerdatei darf den Build nicht stoeren und nicht
    # beschaedigt werden.
    Reset-SandboxDist
    $before = Get-DistFingerprint
    $lockedPath = Join-Path $sandboxDist "Verbrauch.txt"
    $lockStream = $null

    try {
        $lockStream = [System.IO.File]::Open($lockedPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        $exitCode = Invoke-SandboxBuild
    }
    finally {
        if ($lockStream -ne $null) {
            $lockStream.Dispose()
        }
    }

    if ($exitCode -ne 0) {
        throw "Szenario 'gesperrte Datei': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    Assert-SandboxExecutableExists -Scenario "gesperrte Datei"
    Assert-FingerprintEqual -Scenario "gesperrte Datei" -Expected $before -Actual (Get-DistFingerprint)
    Assert-NoBuildBackupCreated -Scenario "gesperrte Datei"
    Write-Host "OK  gesperrte Datei: Build erfolgreich, Datei unveraendert"

    # Szenario 7: Laufzeit-Logs bleiben beim Build erhalten.
    Reset-SandboxDist
    $logDirectory = Join-Path $sandboxDist "TrafficView\Logs"
    New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
    $logPath = Join-Path $logDirectory "TrafficView.log"
    [System.IO.File]::WriteAllText($logPath, "diagnose-zeile")

    $exitCode = Invoke-SandboxBuild
    if ($exitCode -ne 0) {
        throw "Szenario 'Logs bleiben erhalten': Exit-Code $exitCode. Build-Protokoll: $buildLogPath"
    }

    if (-not (Test-Path -LiteralPath $logPath)) {
        throw "Szenario 'Logs bleiben erhalten': Der Build hat den Laufzeit-Logordner geloescht."
    }

    if ((Get-Content -LiteralPath $logPath -Raw).IndexOf("diagnose-zeile", [System.StringComparison]::Ordinal) -lt 0) {
        throw "Szenario 'Logs bleiben erhalten': Der Loginhalt wurde veraendert."
    }

    Write-Host "OK  Laufzeit-Logs bleiben beim Build erhalten"

    Write-Host ""
    Write-Host "Build-Nutzerdatenschutz-Tests bestanden."
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

