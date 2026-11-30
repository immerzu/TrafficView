$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

function Test-ScriptSyntax {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ScriptPath
    )

    $tokens = $null
    $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$errors) | Out-Null

    if ($errors -and $errors.Count -gt 0) {
        throw "PowerShell-Syntaxfehler in ${ScriptPath}: $($errors[0].Message)"
    }
}

function Invoke-UserDataRestoreProcess {
    param(
        [Parameter(Mandatory = $true)]
        [string]$AppDirectory,

        [Parameter(Mandatory = $true)]
        [string]$BackupPath,

        [Parameter(Mandatory = $true)]
        [string]$OutputPrefix,

        [string]$BackupRoot,

        [string[]]$ExtraArguments = @()
    )

    $stdoutPath = "${OutputPrefix}.out"
    $stderrPath = "${OutputPrefix}.err"

    $arguments = @(
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-File",
        (Join-Path $repoRoot "Backup-UserData.ps1"),
        "-Mode",
        "Restore",
        "-AppDirectory",
        $AppDirectory,
        "-BackupPath",
        $BackupPath
    )

    if (-not [string]::IsNullOrWhiteSpace($BackupRoot)) {
        $arguments += @("-BackupRoot", $BackupRoot)
    }

    $arguments += $ExtraArguments

    return Start-Process -FilePath "powershell" -ArgumentList $arguments -Wait -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
}

function Invoke-UserDataBackupProcess {
    param(
        [Parameter(Mandatory = $true)]
        [string]$AppDirectory,

        [Parameter(Mandatory = $true)]
        [string]$BackupRoot,

        [Parameter(Mandatory = $true)]
        [string]$OutputPrefix,

        [string[]]$ExtraArguments = @()
    )

    $stdoutPath = "${OutputPrefix}.out"
    $stderrPath = "${OutputPrefix}.err"

    $arguments = @(
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-File",
        (Join-Path $repoRoot "Backup-UserData.ps1"),
        "-AppDirectory",
        $AppDirectory,
        "-BackupRoot",
        $BackupRoot
    )

    $arguments += $ExtraArguments

    return Start-Process -FilePath "powershell" -ArgumentList $arguments -Wait -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
}

function Test-UserDataBackupRestore {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupRoot = Join-Path $tempRoot "backups"

    New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
    Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "usage" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.archiv.202604.txt.gz") -Value "archive" -Encoding ASCII

    try {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "Backup-UserData.ps1") -AppDirectory $appDirectory -BackupRoot $backupRoot
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-UserData.ps1 Backup ist fehlgeschlagen."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Select-Object -First 1
        if (-not $backupDirectory) {
            throw "Backup-UserData.ps1 hat keinen Backup-Ordner erstellt."
        }

        $manifestPath = Join-Path $backupDirectory.FullName "TrafficView.UserDataBackup.manifest.txt"
        if (-not (Test-Path -LiteralPath $manifestPath)) {
            throw "Backup-UserData.ps1 hat kein Manifest erstellt."
        }

        $manifestText = Get-Content -LiteralPath $manifestPath -Raw
        if ($manifestText.IndexOf("FileCount=3", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Backup-Manifest enthaelt nicht die erwartete Dateianzahl."
        }

        Remove-Item -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Force
        Remove-Item -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Force
        Remove-Item -LiteralPath (Join-Path $appDirectory "Verbrauch.archiv.202604.txt.gz") -Force
        Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=old" -Encoding ASCII

        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "Backup-UserData.ps1") -Mode Restore -AppDirectory $appDirectory -BackupPath $backupDirectory.FullName -BackupRoot $backupRoot
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-UserData.ps1 Restore ist fehlgeschlagen."
        }

        $expectedFiles = @(
            "TrafficView.settings.ini",
            "Verbrauch.txt",
            "Verbrauch.archiv.202604.txt.gz"
        )

        foreach ($expectedFile in $expectedFiles) {
            if (-not (Test-Path -LiteralPath (Join-Path $appDirectory $expectedFile))) {
                throw "Restore-Datei fehlt: $expectedFile"
            }
        }

        $settingsText = Get-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Raw
        if ($settingsText.IndexOf("LanguageCode=de", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Restore hat bestehende Settings nicht korrekt ersetzt."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreRejectsTamperedBackup {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $restoreDirectory = Join-Path $tempRoot "restore"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "usage" -Encoding ASCII

        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "Backup-UserData.ps1") -AppDirectory $appDirectory -BackupRoot $backupRoot
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-UserData.ps1 Backup fuer Manipulationstest ist fehlgeschlagen."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Select-Object -First 1
        if (-not $backupDirectory) {
            throw "Backup-UserData.ps1 hat keinen Backup-Ordner fuer Manipulationstest erstellt."
        }

        Set-Content -LiteralPath (Join-Path $backupDirectory.FullName "Verbrauch.txt") -Value "abuse" -Encoding ASCII

        $process = Invoke-UserDataRestoreProcess `
            -AppDirectory $restoreDirectory `
            -BackupPath $backupDirectory.FullName `
            -OutputPrefix (Join-Path $tempRoot "restore-tampered") `
            -BackupRoot $backupRoot

        if ($process.ExitCode -eq 0) {
            throw "Backup-UserData.ps1 Restore darf manipulierte Backups nicht akzeptieren."
        }

        if (Test-Path -LiteralPath (Join-Path $restoreDirectory "Verbrauch.txt")) {
            throw "Manipuliertes Backup wurde trotz Manifestfehler wiederhergestellt."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreRejectsIncompleteManifestBackup {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $restoreDirectory = Join-Path $tempRoot "restore"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "usage" -Encoding ASCII

        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "Backup-UserData.ps1") -AppDirectory $appDirectory -BackupRoot $backupRoot
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-UserData.ps1 Backup fuer unvollstaendigen Manifesttest ist fehlgeschlagen."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Select-Object -First 1
        if (-not $backupDirectory) {
            throw "Backup-UserData.ps1 hat keinen Backup-Ordner fuer unvollstaendigen Manifesttest erstellt."
        }

        Remove-Item -LiteralPath (Join-Path $backupDirectory.FullName "Verbrauch.txt") -Force

        $process = Invoke-UserDataRestoreProcess `
            -AppDirectory $restoreDirectory `
            -BackupPath $backupDirectory.FullName `
            -OutputPrefix (Join-Path $tempRoot "restore-incomplete") `
            -BackupRoot $backupRoot

        if ($process.ExitCode -eq 0) {
            throw "Backup-UserData.ps1 Restore darf unvollstaendige manifestierte Backups nicht akzeptieren."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreRejectsEmptyBackup {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $emptyBackupDirectory = Join-Path $tempRoot "empty-backup"

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        New-Item -ItemType Directory -Force -Path $emptyBackupDirectory | Out-Null

        $process = Invoke-UserDataRestoreProcess `
            -AppDirectory $appDirectory `
            -BackupPath $emptyBackupDirectory `
            -OutputPrefix (Join-Path $tempRoot "restore-empty")

        if ($process.ExitCode -eq 0) {
            throw "Backup-UserData.ps1 Restore darf leere Backups nicht akzeptieren."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function New-UserDataTestFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Directory
    )

    New-Item -ItemType Directory -Force -Path $Directory | Out-Null

    Set-Content -LiteralPath (Join-Path $Directory "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "TrafficView.settings.ini_") -Value "LanguageCode=de" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.txt") -Value "2026-11-25T10:00:00.0000000Z|{A}|100|50" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.archiv.txt") -Value "2026-10-01T10:00:00.0000000Z|{A}|1|2" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.archiv.202605.txt.gz") -Value "gz" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.notgespeichert.txt") -Value "2026-11-25T11:00:00.0000000Z|{A}|7|3" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.notgespeichert.abc123.txt") -Value "2026-11-25T11:00:01.0000000Z|{A}|8|4" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.notgespeichert.txt.meta") -Value "version=1" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $Directory "Verbrauch.notgespeichert.abc123.txt.meta") -Value "version=1" -Encoding ASCII

    return @(
        "TrafficView.settings.ini",
        "TrafficView.settings.ini_",
        "Verbrauch.txt",
        "Verbrauch.archiv.txt",
        "Verbrauch.archiv.202605.txt.gz",
        "Verbrauch.notgespeichert.txt",
        "Verbrauch.notgespeichert.abc123.txt",
        "Verbrauch.notgespeichert.txt.meta",
        "Verbrauch.notgespeichert.abc123.txt.meta"
    )
}

function Assert-FilesAreIdentical {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ExpectedDirectory,

        [Parameter(Mandatory = $true)]
        [string]$ActualDirectory,

        [Parameter(Mandatory = $true)]
        [string[]]$FileNames
    )

    foreach ($name in $FileNames) {
        $expectedPath = Join-Path $ExpectedDirectory $name
        $actualPath = Join-Path $ActualDirectory $name

        if (-not (Test-Path -LiteralPath $actualPath)) {
            throw "Datei fehlt: $actualPath"
        }

        $expectedHash = (Get-FileHash -LiteralPath $expectedPath -Algorithm SHA256).Hash
        $actualHash = (Get-FileHash -LiteralPath $actualPath -Algorithm SHA256).Hash
        if ($expectedHash -ne $actualHash) {
            throw "Datei weicht ab: $name"
        }
    }
}

function Test-UserDataBackupIncludesRescueTransactions {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        $expectedFiles = @(New-UserDataTestFiles -Directory $appDirectory)

        $process = Invoke-UserDataBackupProcess -AppDirectory $appDirectory -BackupRoot $backupRoot -OutputPrefix (Join-Path $tempRoot "backup-rescue")
        if ($process.ExitCode -ne 0) {
            throw "Backup-UserData.ps1 hat die Sicherung mit Rettungsdaten nicht erstellt."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Where-Object { $_.Name -notlike "*_vor-restore" } | Select-Object -First 1
        if (-not $backupDirectory) {
            throw "Kein Sicherungsordner fuer Rettungsdaten gefunden."
        }

        $manifestText = Get-Content -LiteralPath (Join-Path $backupDirectory.FullName "TrafficView.UserDataBackup.manifest.txt") -Raw
        if ($manifestText.IndexOf("FileCount=$($expectedFiles.Count)", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Sicherung enthaelt nicht alle Rettungsdateien (erwartet $($expectedFiles.Count))."
        }

        Assert-FilesAreIdentical -ExpectedDirectory $appDirectory -ActualDirectory $backupDirectory.FullName -FileNames $expectedFiles
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreRestoresRescueTransactionsAndRemovesStaleFiles {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        $expectedFiles = @(New-UserDataTestFiles -Directory $appDirectory)

        $backupProcess = Invoke-UserDataBackupProcess -AppDirectory $appDirectory -BackupRoot $backupRoot -OutputPrefix (Join-Path $tempRoot "backup-rescue")
        if ($backupProcess.ExitCode -ne 0) {
            throw "Sicherung fuer Rettungsdaten-Restore fehlgeschlagen."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Where-Object { $_.Name -notlike "*_vor-restore" } | Select-Object -First 1
        if (-not $backupDirectory) {
            throw "Kein Sicherungsordner fuer Rettungsdaten-Restore gefunden."
        }

        # Zielstand veraendern und veraltete Dateien anlegen.
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "2026-11-26T10:00:00.0000000Z|{A}|999|999" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.notgespeichert.txt") -Value "abuse" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.archiv.199901.txt.gz") -Value "stale" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.notgespeichert.stale.txt") -Value "stale" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.notgespeichert.stale.txt.meta") -Value "stale" -Encoding ASCII

        $restoreProcess = Invoke-UserDataRestoreProcess `
            -AppDirectory $appDirectory `
            -BackupPath $backupDirectory.FullName `
            -OutputPrefix (Join-Path $tempRoot "restore-rescue") `
            -BackupRoot $backupRoot

        if ($restoreProcess.ExitCode -ne 0) {
            throw "Restore mit Rettungsdaten ist fehlgeschlagen."
        }

        Assert-FilesAreIdentical -ExpectedDirectory $backupDirectory.FullName -ActualDirectory $appDirectory -FileNames $expectedFiles

        foreach ($staleName in @("Verbrauch.archiv.199901.txt.gz", "Verbrauch.notgespeichert.stale.txt", "Verbrauch.notgespeichert.stale.txt.meta")) {
            if (Test-Path -LiteralPath (Join-Path $appDirectory $staleName)) {
                throw "Veraltete Nutzerdatei wurde nach dem Restore nicht entfernt: $staleName"
            }
        }

        $preRestoreDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Where-Object { $_.Name -like "*_vor-restore" } | Select-Object -First 1
        if (-not $preRestoreDirectory) {
            throw "Der vorherige Stand wurde vor dem Restore nicht gesichert."
        }

        $preRestoreUsage = Get-Content -LiteralPath (Join-Path $preRestoreDirectory.FullName "Verbrauch.txt") -Raw
        if ($preRestoreUsage.IndexOf("999", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Die Vorher-Sicherung enthaelt nicht den ueberschriebenen Stand."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreInterruptedKeepsPreviousState {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "backup-usage" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=de" -Encoding ASCII

        $backupProcess = Invoke-UserDataBackupProcess -AppDirectory $appDirectory -BackupRoot $backupRoot -OutputPrefix (Join-Path $tempRoot "backup-interrupted")
        if ($backupProcess.ExitCode -ne 0) {
            throw "Sicherung fuer den Abbruchtest fehlgeschlagen."
        }

        $backupDirectory = Get-ChildItem -LiteralPath $backupRoot -Directory | Where-Object { $_.Name -notlike "*_vor-restore" } | Select-Object -First 1

        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "current-usage" -Encoding ASCII
        Set-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Value "LanguageCode=fr" -Encoding ASCII

        $usagePath = Join-Path $appDirectory "Verbrauch.txt"
        $lockStream = $null
        try {
            $lockStream = [System.IO.File]::Open($usagePath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)

            $restoreProcess = Invoke-UserDataRestoreProcess `
                -AppDirectory $appDirectory `
                -BackupPath $backupDirectory.FullName `
                -OutputPrefix (Join-Path $tempRoot "restore-interrupted") `
                -BackupRoot $backupRoot

            if ($restoreProcess.ExitCode -eq 0) {
                throw "Restore darf bei gesperrter Zieldatei nicht erfolgreich sein."
            }
        }
        finally {
            if ($lockStream -ne $null) {
                $lockStream.Dispose()
            }
        }

        $usageText = Get-Content -LiteralPath $usagePath -Raw
        if ($usageText.IndexOf("current-usage", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Gesperrte Datei wurde trotz Abbruch veraendert."
        }

        $settingsText = Get-Content -LiteralPath (Join-Path $appDirectory "TrafficView.settings.ini") -Raw
        if ($settingsText.IndexOf("LanguageCode=fr", [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Abbruch der Wiederherstellung hat den vorherigen Stand nicht erhalten."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataRestoreRequiresManifest {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupDirectory = Join-Path $tempRoot "backup"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        New-Item -ItemType Directory -Force -Path $backupDirectory | Out-Null
        Set-Content -LiteralPath (Join-Path $backupDirectory "Verbrauch.txt") -Value "usage" -Encoding ASCII

        $rejected = Invoke-UserDataRestoreProcess `
            -AppDirectory $appDirectory `
            -BackupPath $backupDirectory `
            -OutputPrefix (Join-Path $tempRoot "restore-no-manifest") `
            -BackupRoot $backupRoot

        if ($rejected.ExitCode -eq 0) {
            throw "Restore ohne Manifest darf nicht erfolgreich sein."
        }

        $allowed = Invoke-UserDataRestoreProcess `
            -AppDirectory $appDirectory `
            -BackupPath $backupDirectory `
            -OutputPrefix (Join-Path $tempRoot "restore-no-manifest-allowed") `
            -BackupRoot $backupRoot `
            -ExtraArguments @("-AllowMissingManifest")

        if ($allowed.ExitCode -ne 0) {
            throw "Restore mit -AllowMissingManifest ist fehlgeschlagen."
        }

        if (-not (Test-Path -LiteralPath (Join-Path $appDirectory "Verbrauch.txt"))) {
            throw "Restore mit -AllowMissingManifest hat die Datei nicht wiederhergestellt."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-UserDataBackupRefusesRunningApp {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewTooling_" + [Guid]::NewGuid().ToString("N"))
    $appDirectory = Join-Path $tempRoot "app"
    $backupRoot = Join-Path $tempRoot "backups"
    $dummyProcess = $null

    try {
        New-Item -ItemType Directory -Force -Path $appDirectory | Out-Null
        Set-Content -LiteralPath (Join-Path $appDirectory "Verbrauch.txt") -Value "usage" -Encoding ASCII

        $powerShellPath = (Get-Process -Id $PID).Path
        Copy-Item -LiteralPath $powerShellPath -Destination (Join-Path $appDirectory "TrafficView.exe") -Force

        $dummyProcess = Start-Process -FilePath (Join-Path $appDirectory "TrafficView.exe") `
            -ArgumentList @("-NoProfile", "-Command", "Start-Sleep -Seconds 8") `
            -PassThru -WindowStyle Hidden
        Start-Sleep -Milliseconds 1200

        $refused = Invoke-UserDataBackupProcess -AppDirectory $appDirectory -BackupRoot $backupRoot -OutputPrefix (Join-Path $tempRoot "backup-running")
        if ($refused.ExitCode -eq 0) {
            throw "Sicherung bei laufender Anwendung muss kontrolliert verweigert werden."
        }

        $allowed = Invoke-UserDataBackupProcess -AppDirectory $appDirectory -BackupRoot $backupRoot -OutputPrefix (Join-Path $tempRoot "backup-running-allowed") -ExtraArguments @("-AllowRunningApp")
        if ($allowed.ExitCode -ne 0) {
            throw "Sicherung mit -AllowRunningApp ist fehlgeschlagen."
        }
    }
    finally {
        if ($dummyProcess -ne $null -and -not $dummyProcess.HasExited) {
            $dummyProcess.Kill()
            $dummyProcess.WaitForExit(5000) | Out-Null
        }

        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Test-CodeRepositoryRestoreSafety {
    $scriptPath = Join-Path $repoRoot "Backup-CodeRepository.ps1"
    $scriptText = Get-Content -LiteralPath $scriptPath -Raw

    if ($scriptText.IndexOf('Copy-Item -LiteralPath "$snapshotPath\*"', [System.StringComparison]::Ordinal) -ge 0) {
        throw "Backup-CodeRepository.ps1 nutzt weiterhin -LiteralPath mit einem Platzhalter."
    }

    if ($scriptText.IndexOf('Copy-Item -Path (Join-Path $snapshotPath "*")', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Backup-CodeRepository.ps1 kopiert den Snapshot nicht mehr per Platzhalter."
    }

    if ($scriptText.IndexOf('Remove-Item -LiteralPath $targetRepoPath -Recurse -Force', [System.StringComparison]::Ordinal) -ge 0) {
        throw "Backup-CodeRepository.ps1 loescht das Zielverzeichnis weiterhin rekursiv."
    }

    if ($scriptText.IndexOf('.vor-restore-', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Backup-CodeRepository.ps1 sichert den vorhandenen Stand beim Restore nicht."
    }
}

$scriptsToParse = @(
    "Backup-UserData.ps1",
    "Bump-Version.ps1",
    "Build-DisplayModeAssets.ps1",
    "Create-PortableRelease.ps1",
    "portable-release.ps1",
    "build.ps1",
    "tests\Run-BuildUserDataTests.ps1",
    "tests\Run-ReleaseFailureTests.ps1",
    "tests\Run-ReleaseSafetyTests.ps1",
    "tests\Run-AllTests.ps1",
    "tests\Run-ReleaseScriptTests.ps1",
    "tests\Run-SmokeTests.ps1",
    "tests\Run-ClassificationTests.ps1"
)

foreach ($relativeScriptPath in $scriptsToParse) {
    Test-ScriptSyntax -ScriptPath (Join-Path $repoRoot $relativeScriptPath)
}

function Test-ImportSkinRejectsOversizedIni {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewSkinIni_" + [Guid]::NewGuid().ToString("N"))
    $skinDir = Join-Path $tempRoot "TestSkin"

    try {
        New-Item -ItemType Directory -Force -Path $skinDir | Out-Null

        Set-Content -LiteralPath (Join-Path $skinDir "skin.ini") -Value ([string]::new('X', 65537)) -Encoding ASCII -NoNewline

        @("TrafficView.panel.90.png", "TrafficView.panel.png", "TrafficView.panel.110.png", "TrafficView.panel.125.png", "TrafficView.panel.150.png") | ForEach-Object {
            Set-Content -LiteralPath (Join-Path $skinDir $_) -Value "" -Encoding ASCII
        }

        $stdoutPath = Join-Path $tempRoot "import-stdout.txt"
        $stderrPath = Join-Path $tempRoot "import-stderr.txt"
        $process = Start-Process -FilePath "powershell" -ArgumentList @(
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            (Join-Path $repoRoot "Import-Skin.ps1"),
            "-SourceSkinDirectory",
            $skinDir,
            "-ReplaceExisting"
        ) -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

        if ($process.ExitCode -eq 0) {
            throw "Import-Skin.ps1 hat uebergrosse skin.ini akzeptiert."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-ImportSkinRejectsOversizedPng {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewSkinPng_" + [Guid]::NewGuid().ToString("N"))
    $skinDir = Join-Path $tempRoot "TestSkin"

    try {
        New-Item -ItemType Directory -Force -Path $skinDir | Out-Null

        Set-Content -LiteralPath (Join-Path $skinDir "skin.ini") -Value "Id=TestSkin`r`nDisplayNameFallback=TestSkin" -Encoding ASCII

        Add-Type -AssemblyName System.Drawing

        $bmp90 = New-Object System.Drawing.Bitmap(92, 50)
        $bmp90.Save((Join-Path $skinDir "TrafficView.panel.90.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp90.Dispose()

        @("TrafficView.panel.110.png", "TrafficView.panel.125.png", "TrafficView.panel.150.png") | ForEach-Object {
            Set-Content -LiteralPath (Join-Path $skinDir $_) -Value "" -Encoding ASCII
        }

        $oversizedPngPath = Join-Path $skinDir "TrafficView.panel.png"
        $pngSignature = [byte[]](0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)
        $oversizedBytes = New-Object byte[] (2 * 1024 * 1024 + 1)
        [Array]::Copy($pngSignature, $oversizedBytes, $pngSignature.Length)
        [System.IO.File]::WriteAllBytes($oversizedPngPath, $oversizedBytes)

        $stdoutPath = Join-Path $tempRoot "import-stdout.txt"
        $stderrPath = Join-Path $tempRoot "import-stderr.txt"
        $process = Start-Process -FilePath "powershell" -ArgumentList @(
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            (Join-Path $repoRoot "Import-Skin.ps1"),
            "-SourceSkinDirectory",
            $skinDir,
            "-ReplaceExisting"
        ) -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

        if ($process.ExitCode -eq 0) {
            throw "Import-Skin.ps1 hat uebergrosses PNG akzeptiert."
        }

        $stderrText = Get-Content -LiteralPath $stderrPath -Raw
        if ($stderrText -notmatch "zu gross") {
            throw "Import-Skin.ps1 hat uebergrosses PNG ohne Groessenfehler abgelehnt: $stderrText"
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-ImportSkinRejectsOversizedBitmapDimensions {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewSkinDim_" + [Guid]::NewGuid().ToString("N"))
    $skinDir = Join-Path $tempRoot "TestSkin"

    try {
        New-Item -ItemType Directory -Force -Path $skinDir | Out-Null

        Set-Content -LiteralPath (Join-Path $skinDir "skin.ini") -Value "Id=TestSkin`r`nDisplayNameFallback=TestSkin" -Encoding ASCII

        Add-Type -AssemblyName System.Drawing

        $bmp90 = New-Object System.Drawing.Bitmap(92, 50)
        $bmp90.Save((Join-Path $skinDir "TrafficView.panel.90.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp90.Dispose()

        $bmpOversized = New-Object System.Drawing.Bitmap(4097, 1)
        try {
            $bmpOversized.Save((Join-Path $skinDir "TrafficView.panel.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $bmpOversized.Dispose()
        }

        @("TrafficView.panel.110.png", "TrafficView.panel.125.png", "TrafficView.panel.150.png") | ForEach-Object {
            Set-Content -LiteralPath (Join-Path $skinDir $_) -Value "" -Encoding ASCII
        }

        $stdoutPath = Join-Path $tempRoot "import-stdout.txt"
        $stderrPath = Join-Path $tempRoot "import-stderr.txt"
        $process = Start-Process -FilePath "powershell" -ArgumentList @(
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            (Join-Path $repoRoot "Import-Skin.ps1"),
            "-SourceSkinDirectory",
            $skinDir,
            "-ReplaceExisting"
        ) -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

        if ($process.ExitCode -eq 0) {
            throw "Import-Skin.ps1 hat uebergrosse Bitmap-Dimensionen akzeptiert."
        }

        $stderrText = Get-Content -LiteralPath $stderrPath -Raw
        if ($stderrText -notmatch "4097") {
            throw "Import-Skin.ps1 hat uebergrosse Bitmap-Dimensionen ohne Dimensionsfehler abgelehnt: $stderrText"
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-CodeRepositoryBackupSandbox {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewCodeBackup_" + [Guid]::NewGuid().ToString("N"))
    $repoDir = Join-Path $tempRoot "repo"
    $backupRoot = Join-Path $tempRoot "backups"

    try {
        New-Item -ItemType Directory -Force -Path $repoDir | Out-Null
        New-Item -ItemType Directory -Force -Path (Join-Path $tempRoot "TrafficView\docs") | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot "Backup-CodeRepository.ps1") -Destination $repoDir -Force

        Set-Content -LiteralPath (Join-Path $tempRoot "AGENTS.md") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\README.md") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\Manual.txt") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\docs\manual-test-log.md") -Value "Sandbox" -Encoding UTF8

        Push-Location $repoDir
        $previousErrorActionPreference = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        try {
            & git init 2>$null | Out-Null
            & git config user.email "sandbox@example.invalid" 2>$null
            & git config user.name "Sandbox" 2>$null
            Set-Content -LiteralPath (Join-Path $repoDir "datei.txt") -Value "inhalt" -Encoding UTF8
            & git add . 2>$null | Out-Null
            & git commit -m "init" 2>$null | Out-Null
            if ($LASTEXITCODE -ne 0) {
                throw "Sandbox-Repository konnte nicht initialisiert werden."
            }
        }
        finally {
            $ErrorActionPreference = $previousErrorActionPreference
            Pop-Location
        }

        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoDir "Backup-CodeRepository.ps1") -Mode Backup -BackupRoot $backupRoot 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-CodeRepository.ps1 ist in der Sandbox fehlgeschlagen."
        }

        $bundle = @(Get-ChildItem -LiteralPath $backupRoot -Recurse -File -Filter "TrafficView.git.bundle" -ErrorAction SilentlyContinue | Select-Object -First 1)
        if ($bundle.Count -eq 0 -or $bundle[0].Length -le 0) {
            throw "Backup-CodeRepository.ps1 hat kein Git-Bundle erzeugt."
        }

        $manifest = @(Get-ChildItem -LiteralPath $backupRoot -Recurse -File -Filter "TrafficView_CodeBackup.manifest.txt" -ErrorAction SilentlyContinue | Select-Object -First 1)
        if ($manifest.Count -eq 0 -or $manifest[0].Length -le 0) {
            throw "Backup-CodeRepository.ps1 hat kein Manifest erzeugt."
        }

        $manifestText = [System.IO.File]::ReadAllText($manifest[0].FullName)
        if ($manifestText.IndexOf("HeadCommit=", [System.StringComparison]::Ordinal) -lt 0) {
            throw "Das Backup-Manifest enthaelt keinen HeadCommit."
        }

        $zip = @(Get-ChildItem -LiteralPath $backupRoot -Filter "*.zip" -ErrorAction SilentlyContinue | Select-Object -First 1)
        if ($zip.Count -eq 0) {
            throw "Backup-CodeRepository.ps1 hat kein Backup-ZIP erzeugt."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Test-CodeRepositoryRestoreSandbox {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewCodeRestore_" + [Guid]::NewGuid().ToString("N"))
    $repoDir = Join-Path $tempRoot "repo"
    $backupRoot = Join-Path $tempRoot "backups"
    $scriptPath = Join-Path $repoDir "Backup-CodeRepository.ps1"

    try {
        New-Item -ItemType Directory -Force -Path $repoDir | Out-Null
        New-Item -ItemType Directory -Force -Path (Join-Path $tempRoot "TrafficView\docs") | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot "Backup-CodeRepository.ps1") -Destination $repoDir -Force

        Set-Content -LiteralPath (Join-Path $tempRoot "AGENTS.md") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\README.md") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\Manual.txt") -Value "Sandbox" -Encoding UTF8
        Set-Content -LiteralPath (Join-Path $tempRoot "TrafficView\docs\manual-test-log.md") -Value "Sandbox" -Encoding UTF8

        Push-Location $repoDir
        $previousErrorActionPreference = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        try {
            & git init 2>$null | Out-Null
            & git config user.email "sandbox@example.invalid" 2>$null
            & git config user.name "Sandbox" 2>$null
            Set-Content -LiteralPath (Join-Path $repoDir "datei.txt") -Value "alt" -Encoding UTF8
            & git add . 2>$null | Out-Null
            & git commit -m "alt" 2>$null | Out-Null
            $headCommit = (& git rev-parse HEAD).Trim()
            if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($headCommit)) {
                throw "Sandbox-Repository konnte nicht initialisiert werden."
            }
        }
        finally {
            $ErrorActionPreference = $previousErrorActionPreference
            Pop-Location
        }

        & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Mode Backup -BackupRoot $backupRoot 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Backup-CodeRepository.ps1 ist in der Restore-Sandbox fehlgeschlagen."
        }

        $bundle = @(Get-ChildItem -LiteralPath $backupRoot -Recurse -File -Filter "TrafficView.git.bundle" | Select-Object -First 1)
        if ($bundle.Count -eq 0) {
            throw "Restore-Sandbox: kein Git-Bundle erzeugt."
        }

        $backupDirectory = Split-Path -Parent $bundle[0].FullName

        # Neuer Commit nach dem Backup: Der Restore muss den gesicherten Stand liefern.
        Push-Location $repoDir
        $ErrorActionPreference = "Continue"
        try {
            Set-Content -LiteralPath (Join-Path $repoDir "datei.txt") -Value "neu" -Encoding UTF8
            & git add . 2>$null | Out-Null
            & git commit -m "neu" 2>$null | Out-Null
        }
        finally {
            $ErrorActionPreference = $previousErrorActionPreference
            Pop-Location
        }

        $inputPath = Join-Path $tempRoot "restore-input.txt"
        $stdoutPath = Join-Path $tempRoot "restore-out.txt"
        $stderrPath = Join-Path $tempRoot "restore-err.txt"
        Set-Content -LiteralPath $inputPath -Value "`nj`nj" -NoNewline

        $process = Start-Process -FilePath "powershell" `
            -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $scriptPath, "-Mode", "Restore", "-BackupPath", $backupDirectory) `
            -WorkingDirectory $tempRoot `
            -RedirectStandardInput $inputPath `
            -RedirectStandardOutput $stdoutPath `
            -RedirectStandardError $stderrPath `
            -PassThru `
            -Wait

        if ($process.ExitCode -ne 0) {
            $errorText = ""
            if (Test-Path -LiteralPath $stderrPath) { $errorText = [System.IO.File]::ReadAllText($stderrPath) }
            throw "Restore in der Sandbox ist fehlgeschlagen (Exit $($process.ExitCode)): $errorText"
        }

        $restoredDirectory = Join-Path $tempRoot "TrafficView"
        if (-not (Test-Path -LiteralPath (Join-Path $restoredDirectory ".git"))) {
            throw "Restore-Sandbox: wiederhergestelltes Repository fehlt."
        }

        $restoredHead = (& git -C $restoredDirectory rev-parse HEAD).Trim()
        if ($restoredHead -ne $headCommit) {
            throw "Restore-Sandbox: HEAD '$restoredHead' entspricht nicht dem Backup-HEAD '$headCommit'."
        }

        $restoredContent = [System.IO.File]::ReadAllText((Join-Path $restoredDirectory "datei.txt"))
        if ($restoredContent.Trim() -ne "alt") {
            throw "Restore-Sandbox: der gesicherte Dateiinhalt wurde nicht wiederhergestellt."
        }

        if (@(Get-ChildItem -LiteralPath $tempRoot -Directory -Filter "TrafficView.vor-restore-*" -ErrorAction SilentlyContinue).Count -eq 0) {
            throw "Restore-Sandbox: der vorhandene Stand wurde nicht beiseitegelegt."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Test-LanguageFileSyntax {
    $path = Join-Path $repoRoot "TrafficView.languages.ini"
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Sprachdatei fehlt: $path"
    }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ($bytes.Length -eq 0) {
        throw "Sprachdatei ist leer."
    }

    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        throw "Sprachdatei beginnt mit einem BOM; erwartet wird UTF-8 ohne BOM."
    }

    $text = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
    $section = $null
    $seen = @{}
    $sections = @{}
    $lines = $text -split "`n"

    foreach ($rawLine in $lines) {
        $line = $rawLine.TrimEnd("`r").Trim()
        if ($line.Length -eq 0 -or $line.StartsWith(";") -or $line.StartsWith("#")) {
            continue
        }

        if ($line.StartsWith("[")) {
            $end = $line.IndexOf("]")
            if ($end -le 1) {
                throw "Ungueltige Abschnittszeile: $line"
            }

            $section = $line.Substring(1, $end - 1).Trim()
            $sections[$section] = $true
            continue
        }

        $equals = $line.IndexOf("=")
        if ($equals -le 0 -or -not $section) {
            throw "Ungueltige Zeile ausserhalb eines Abschnitts: $line"
        }

        $key = $line.Substring(0, $equals).Trim()
        $uniqueKey = $section + "|" + $key
        if ($seen.ContainsKey($uniqueKey)) {
            throw "Doppelter Sprachschluessel: [$section] $key"
        }

        $seen[$uniqueKey] = $true
    }

    foreach ($expected in @("de", "en", "ru", "zh-Hans")) {
        if (-not $sections.ContainsKey($expected)) {
            throw "Sprachabschnitt fehlt: [$expected]"
        }
    }

    $utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
    try {
        $utf8Strict.GetString($bytes) | Out-Null
    }
    catch {
        throw "Sprachdatei ist kein gueltiges UTF-8."
    }
}

function Test-ImportSkinAcceptsRenamedTarget {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewSkinRename_" + [Guid]::NewGuid().ToString("N"))
    $sandbox = Join-Path $tempRoot "repo"
    $sandboxSkins = Join-Path $sandbox "Skins"
    $sourceSkin = Join-Path $tempRoot "TestSkin"
    $targetId = "renamed-skin"

    try {
        Add-Type -AssemblyName System.Drawing
        New-Item -ItemType Directory -Force -Path $sandboxSkins, $sourceSkin | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot "Import-Skin.ps1") -Destination $sandbox -Force
        Copy-Item -LiteralPath (Join-Path $repoRoot "SkinValidation.ps1") -Destination $sandbox -Force

        Set-Content -LiteralPath (Join-Path $sourceSkin "skin.ini") -Value "Id=TestSkin`r`nDisplayNameFallback=TestSkin" -Encoding ASCII
        foreach ($asset in @(
            @{ Name = "TrafficView.panel.png"; Width = 102; Height = 56 },
            @{ Name = "TrafficView.panel.90.png"; Width = 92; Height = 50 },
            @{ Name = "TrafficView.panel.110.png"; Width = 112; Height = 62 },
            @{ Name = "TrafficView.panel.125.png"; Width = 128; Height = 70 },
            @{ Name = "TrafficView.panel.150.png"; Width = 153; Height = 84 }
        )) {
            $bitmap = New-Object System.Drawing.Bitmap $asset.Width, $asset.Height
            $bitmap.Save((Join-Path $sourceSkin $asset.Name), [System.Drawing.Imaging.ImageFormat]::Png)
            $bitmap.Dispose()
        }

        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $sandbox "Import-Skin.ps1") `
            -SourceSkinDirectory $sourceSkin `
            -TargetSkinId $targetId
        if ($LASTEXITCODE -ne 0) {
            throw "Import-Skin.ps1 hat einen umbenannten Ziel-Skin nicht importiert (Exit $LASTEXITCODE)."
        }

        $importedSkin = Join-Path $sandboxSkins $targetId
        if (-not (Test-Path -LiteralPath $importedSkin)) {
            throw "Der umbenannte Skin wurde nicht angelegt: $importedSkin"
        }

        # Der anschliessende Build muss denselben Skin akzeptieren (DUP-001).
        . (Join-Path $sandbox "SkinValidation.ps1")
        Test-SkinDirectory -SkinDirectoryPath $importedSkin
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

function Test-ImportSkinRejectsInvalidTargetId {
    $scriptPath = Join-Path $repoRoot "Import-Skin.ps1"
    $scriptText = [System.IO.File]::ReadAllText($scriptPath)
    if ($scriptText.IndexOf('$TargetSkinId', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Import-Skin.ps1 verwendet -TargetSkinId nicht."
    }

    if ($scriptText.IndexOf('^[A-Za-z0-9_-]{1,64}$', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Import-Skin.ps1 validiert die Ziel-ID nicht."
    }

    if ($scriptText.IndexOf('.backup-', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Import-Skin.ps1 legt den vorhandenen Skin nicht beiseite."
    }
}

function Test-PortableReleaseSha256 {
    $tempRoot = Join-Path $env:TEMP ("TrafficViewSha256_" + [Guid]::NewGuid().ToString("N"))
    $releaseName = "TrafficView_Portable_ShaTest"
    $zipPath = Join-Path $tempRoot ($releaseName + ".zip")
    $sha256Path = $zipPath + ".sha256"

    try {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "Create-PortableRelease.ps1") `
            -OutputRoot $tempRoot `
            -ReleaseName $releaseName `
            -SkipBuild `
            -SkipTests
        if ($LASTEXITCODE -ne 0) {
            throw "Create-PortableRelease.ps1 fuer SHA256-Test ist fehlgeschlagen."
        }

        if (-not (Test-Path -LiteralPath $zipPath)) {
            throw "ZIP fehlt: $zipPath"
        }

        if (-not (Test-Path -LiteralPath $sha256Path)) {
            throw "SHA256-Begleitdatei fehlt: $sha256Path"
        }

        $sha256Content = (Get-Content -LiteralPath $sha256Path -Raw).Trim()
        if ($sha256Content -notmatch '^[0-9a-f]{64}  .+\.zip$') {
            throw "SHA256-Begleitdatei hat unerwartetes Format: $sha256Content"
        }

        $parts = $sha256Content -split '  '
        $hashFromFile = $parts[0]
        $fileNameFromFile = $parts[1]

        $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hashFromFile -ne $zipHash) {
            throw "SHA256-Hash stimmt nicht ueberein: Datei=$hashFromFile Get-FileHash=$zipHash"
        }

        $zipFileName = Split-Path -Leaf $zipPath
        if ($fileNameFromFile -ne $zipFileName) {
            throw "ZIP-Dateiname in SHA256-Datei stimmt nicht: '$fileNameFromFile' vs '$zipFileName'"
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }
}

Test-UserDataBackupRestore
Test-UserDataRestoreRejectsTamperedBackup
Test-UserDataRestoreRejectsIncompleteManifestBackup
Test-UserDataRestoreRejectsEmptyBackup
Test-UserDataBackupIncludesRescueTransactions
Test-UserDataRestoreRestoresRescueTransactionsAndRemovesStaleFiles
Test-UserDataRestoreInterruptedKeepsPreviousState
Test-UserDataRestoreRequiresManifest
Test-UserDataBackupRefusesRunningApp
Test-CodeRepositoryRestoreSafety
Test-CodeRepositoryBackupSandbox
Test-CodeRepositoryRestoreSandbox
Test-LanguageFileSyntax
Test-ImportSkinAcceptsRenamedTarget
Test-ImportSkinRejectsInvalidTargetId
Test-PortableReleaseSha256
Test-ImportSkinRejectsOversizedIni
Test-ImportSkinRejectsOversizedPng
Test-ImportSkinRejectsOversizedBitmapDimensions

Write-Host "Tooling script tests passed."

