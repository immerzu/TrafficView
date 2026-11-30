$ErrorActionPreference = "Stop"

# Regressionstest fuer TV-FIX-002: Fehlgeschlagene Pflichtschritte im
# Release-Ablauf muessen den Lauf mit Exit-Code ungleich 0 beenden und duerfen
# weder ein neues Paket aus alten Artefakten erzeugen noch ein vorhandenes
# gueltiges Paket veraendern.
#
# Der Test arbeitet ausschliesslich in einer isolierten Sandbox unter %TEMP%.
# Die beiden Build-Skripte werden dort durch Stubs ersetzt, deren Exit-Code der
# Test steuert; das echte Kompilieren pruefen andere Testschritte.

$repoRoot = Split-Path -Parent $PSScriptRoot
$tempRoot = Join-Path $env:TEMP ("TrafficViewReleaseFailure_" + [Guid]::NewGuid().ToString("N"))
$sandboxRoot = Join-Path $tempRoot "repo"
$sandboxDist = Join-Path $sandboxRoot "dist"
$sandboxOutput = Join-Path $tempRoot "ausgabe"
$releaseName = "TrafficView_Portable_Test"
$oldZipPath = Join-Path $sandboxOutput ($releaseName + ".zip")
$oldZipHashPath = $oldZipPath + ".sha256"
$oldReleaseDirectory = Join-Path $sandboxOutput $releaseName
$assetsExitFile = Join-Path $sandboxRoot "stub-assets.exit"
$buildExitFile = Join-Path $sandboxRoot "stub-build.exit"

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

function New-BuildStub {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ScriptPath,

        [Parameter(Mandatory = $true)]
        [string]$ExitCodeFile,

        [Parameter(Mandatory = $true)]
        [string]$Description
    )

    $content = @"
`$ErrorActionPreference = "Stop"
`$exitCode = 0
if (Test-Path -LiteralPath "$ExitCodeFile") {
    `$exitCode = [int]([System.IO.File]::ReadAllText("$ExitCodeFile").Trim())
}
if (`$exitCode -ne 0) {
    throw "Stub: $Description ist fehlgeschlagen (Exit-Code `$exitCode)."
}
Write-Host "Stub: $Description ok."
"@

    Set-Content -LiteralPath $ScriptPath -Value $content -Encoding ASCII
}

function Set-StubExitCodes {
    param(
        [int]$AssetBuild = 0,

        [int]$ProgramBuild = 0
    )

    Set-Content -LiteralPath $assetsExitFile -Value ([string]$AssetBuild) -Encoding ASCII
    Set-Content -LiteralPath $buildExitFile -Value ([string]$ProgramBuild) -Encoding ASCII
}

function Initialize-Sandbox {
    New-Item -ItemType Directory -Force -Path $sandboxRoot | Out-Null
    New-Item -ItemType Directory -Force -Path $sandboxDist | Out-Null

    Copy-SandboxItem "Create-PortableRelease.ps1"
    Copy-SandboxItem "portable-release.ps1"
    Copy-SandboxItem "ReleaseCommon.ps1"
    Copy-SandboxItem "README.md"
    Copy-SandboxItem "src\AssemblyInfo.cs"

    # Nur die freigegebenen Release-Dateien in dist, keine Nutzerdaten.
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
        Copy-Item -LiteralPath (Join-Path $repoRoot ("dist\" + $relativePath)) -Destination (Join-Path $sandboxDist $relativePath) -Force
    }

    Copy-Item -LiteralPath (Join-Path $repoRoot "dist\DisplayModeAssets") -Destination (Join-Path $sandboxDist "DisplayModeAssets") -Recurse -Force

    New-BuildStub -ScriptPath (Join-Path $sandboxRoot "Build-DisplayModeAssets.ps1") -ExitCodeFile $assetsExitFile -Description "Asset-Build"
    New-BuildStub -ScriptPath (Join-Path $sandboxRoot "build.ps1") -ExitCodeFile $buildExitFile -Description "Programm-Build"
    Set-StubExitCodes
}

function New-ExistingRelease {
    if (Test-Path -LiteralPath $sandboxOutput) {
        Remove-Item -LiteralPath $sandboxOutput -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $oldReleaseDirectory | Out-Null
    Set-Content -LiteralPath (Join-Path $oldReleaseDirectory "release-manifest.json") -Value '{"version":"alt"}' -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $oldReleaseDirectory "TrafficView.exe") -Value "alter-release-stand" -Encoding ASCII

    Compress-Archive -LiteralPath $oldReleaseDirectory -DestinationPath $oldZipPath -CompressionLevel Optimal
    Set-Content -LiteralPath $oldZipHashPath -Value ("0123456789abcdef  " + (Split-Path -Leaf $oldZipPath)) -Encoding ASCII
}

function Get-PreservedArtifactFingerprint {
    $fingerprint = @{}

    foreach ($path in @($oldZipPath, $oldZipHashPath, (Join-Path $oldReleaseDirectory "release-manifest.json"), (Join-Path $oldReleaseDirectory "TrafficView.exe"))) {
        if (Test-Path -LiteralPath $path) {
            $fingerprint[$path] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        }
        else {
            $fingerprint[$path] = "<fehlt>"
        }
    }

    $distExePath = Join-Path $sandboxDist "TrafficView.exe"
    $fingerprint[$distExePath] = (Get-FileHash -LiteralPath $distExePath -Algorithm SHA256).Hash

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
    foreach ($path in $Expected.Keys) {
        if (-not $Actual.ContainsKey($path) -or $Actual[$path] -ne $Expected[$path]) {
            $problems += "$path : $($Expected[$path]) -> $(if ($Actual.ContainsKey($path)) { $Actual[$path] } else { '<fehlt>' })"
        }
    }

    if ($problems.Count -gt 0) {
        throw ("Szenario '{0}': vorhandene Artefakte wurden veraendert:`n  {1}" -f $Scenario, ($problems -join "`n  "))
    }
}

function Invoke-SandboxReleaseScript {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ScriptName,

        [Parameter(Mandatory = $true)]
        [string]$LogPrefix,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    $stdoutPath = "$LogPrefix.out"
    $stderrPath = "$LogPrefix.err"

    $argumentList = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $sandboxRoot $ScriptName)) + $Arguments
    $process = Start-Process -FilePath "powershell" -ArgumentList $argumentList -Wait -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

    return $process.ExitCode
}

function Assert-NoNewPackageCreated {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Scenario
    )

    $zipPath = Join-Path $sandboxOutput ($releaseName + ".zip")
    if (-not (Test-Path -LiteralPath $zipPath)) {
        throw "Szenario '$Scenario': das vorhandene Release-ZIP wurde entfernt."
    }

    $zipArchive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entryCount = @($zipArchive.Entries).Count
    }
    catch {
        throw "Szenario '$Scenario': vorhandenes Release-ZIP ist beschaedigt: $($_.Exception.Message)"
    }
    finally {
        $zipArchive.Dispose()
    }

    if ($entryCount -eq 0) {
        throw "Szenario '$Scenario': vorhandenes Release-ZIP wurde durch ein leeres Paket ersetzt."
    }
}

try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    Initialize-Sandbox

    # Szenario 1: Asset-Build schlaegt fehl.
    New-ExistingRelease
    $before = Get-PreservedArtifactFingerprint
    Set-StubExitCodes -AssetBuild 1 -ProgramBuild 0

    $exitCode = Invoke-SandboxReleaseScript -ScriptName "Create-PortableRelease.ps1" -LogPrefix (Join-Path $tempRoot "asset-fail") `
        -Arguments @("-SkipTests", "-OutputRoot", $sandboxOutput, "-ReleaseName", $releaseName)

    if ($exitCode -eq 0) {
        throw "Szenario 'Asset-Build fehlgeschlagen': Create-PortableRelease.ps1 hat Exit-Code 0 geliefert."
    }

    Assert-NoNewPackageCreated -Scenario "Asset-Build fehlgeschlagen"
    Assert-FingerprintEqual -Scenario "Asset-Build fehlgeschlagen" -Expected $before -Actual (Get-PreservedArtifactFingerprint)
    Write-Host "OK  Asset-Build fehlgeschlagen: Exit $exitCode, vorhandenes Paket unveraendert"

    # Szenario 2: Programm-Build schlaegt fehl.
    New-ExistingRelease
    $before = Get-PreservedArtifactFingerprint
    Set-StubExitCodes -AssetBuild 0 -ProgramBuild 1

    $exitCode = Invoke-SandboxReleaseScript -ScriptName "Create-PortableRelease.ps1" -LogPrefix (Join-Path $tempRoot "build-fail") `
        -Arguments @("-SkipTests", "-OutputRoot", $sandboxOutput, "-ReleaseName", $releaseName)

    if ($exitCode -eq 0) {
        throw "Szenario 'Programm-Build fehlgeschlagen': Create-PortableRelease.ps1 hat Exit-Code 0 geliefert."
    }

    Assert-NoNewPackageCreated -Scenario "Programm-Build fehlgeschlagen"
    Assert-FingerprintEqual -Scenario "Programm-Build fehlgeschlagen" -Expected $before -Actual (Get-PreservedArtifactFingerprint)
    Write-Host "OK  Programm-Build fehlgeschlagen: Exit $exitCode, vorhandenes Paket unveraendert"

    # Szenario 3: beide Schritte erfolgreich -> gueltiges Paket.
    New-ExistingRelease
    Set-StubExitCodes -AssetBuild 0 -ProgramBuild 0

    $exitCode = Invoke-SandboxReleaseScript -ScriptName "Create-PortableRelease.ps1" -LogPrefix (Join-Path $tempRoot "success") `
        -Arguments @("-SkipTests", "-OutputRoot", $sandboxOutput, "-ReleaseName", $releaseName)

    if ($exitCode -ne 0) {
        throw "Szenario 'erfolgreicher Build': Exit-Code $exitCode."
    }

    $newZipPath = Join-Path $sandboxOutput ($releaseName + ".zip")
    if (-not (Test-Path -LiteralPath $newZipPath)) {
        throw "Szenario 'erfolgreicher Build': es wurde kein Release-ZIP erzeugt."
    }

    $zipArchive = [System.IO.Compression.ZipFile]::OpenRead($newZipPath)
    try {
        $entryNames = @($zipArchive.Entries | ForEach-Object { ($_.FullName -replace "\\", "/") })
    }
    finally {
        $zipArchive.Dispose()
    }

    foreach ($requiredEntry in @("release-manifest.json", "TrafficView.exe", "TrafficView.languages.ini", "DisplayModeAssets/Simple/TrafficView.panel.png")) {
        if (-not @($entryNames | Where-Object { $_ -eq $requiredEntry -or $_.EndsWith("/$requiredEntry", [System.StringComparison]::OrdinalIgnoreCase) }).Count) {
            throw "Szenario 'erfolgreicher Build': Pflichteintrag fehlt im ZIP: $requiredEntry"
        }
    }

    $hashLine = (Get-Content -LiteralPath ($newZipPath + ".sha256") -Raw).Trim()
    $actualHash = (Get-FileHash -LiteralPath $newZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hashLine.IndexOf($actualHash, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw "Szenario 'erfolgreicher Build': .sha256 passt nicht zum erzeugten ZIP."
    }

    Write-Host "OK  erfolgreicher Build: gueltiges Paket erzeugt, SHA-256 stimmt"

    # Szenario 4: portable-release.ps1 (packt nur dist, kein Build) - fehlende
    # Pflichtdatei muss den Lauf abbrechen, ohne das vorhandene Paket zu ersetzen.
    New-ExistingRelease
    $before = Get-PreservedArtifactFingerprint
    $manualPath = Join-Path $sandboxDist "Manual.txt"
    Move-Item -LiteralPath $manualPath -Destination ($manualPath + ".weg") -Force

    try {
        $exitCode = Invoke-SandboxReleaseScript -ScriptName "portable-release.ps1" -LogPrefix (Join-Path $tempRoot "portable-fail") `
            -Arguments @("-OutputRoot", $sandboxOutput)

        if ($exitCode -eq 0) {
            throw "Szenario 'portable-release ohne Pflichtdatei': Exit-Code 0 trotz fehlender Manual.txt."
        }
    }
    finally {
        Move-Item -LiteralPath ($manualPath + ".weg") -Destination $manualPath -Force
    }

    $legacyVersionMatch = Select-String -LiteralPath (Join-Path $sandboxRoot "src\AssemblyInfo.cs") `
        -Pattern 'AssemblyVersion\("(?<Version>\d+\.\d+\.\d+)\.\d+"\)' | Select-Object -First 1
    if (-not $legacyVersionMatch) {
        throw "Szenario 'portable-release ohne Pflichtdatei': Version konnte nicht ermittelt werden."
    }

    $legacyZipPath = Join-Path $sandboxOutput ("TrafficView_Portable_{0}.zip" -f $legacyVersionMatch.Matches[0].Groups["Version"].Value)
    if (Test-Path -LiteralPath $legacyZipPath) {
        throw "Szenario 'portable-release ohne Pflichtdatei': es wurde ein Paket erzeugt: $legacyZipPath"
    }

    Assert-FingerprintEqual -Scenario "portable-release ohne Pflichtdatei" -Expected $before -Actual (Get-PreservedArtifactFingerprint)
    Write-Host "OK  portable-release ohne Pflichtdatei: Exit $exitCode, nichts paketiert"

    Write-Host ""
    Write-Host "Release-Fehlerbehandlungs-Tests bestanden."
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

