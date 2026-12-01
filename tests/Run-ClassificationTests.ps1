$ErrorActionPreference = "Stop"

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root "dist"
$captureExe = Join-Path $dist "TrafficView.Capture.exe"
$languagesFile = Join-Path $root "TrafficView.languages.ini"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

Write-Host "Classification: Pflichtdateien"
foreach ($name in @(
    "TrafficView.Capture.exe",
    "Microsoft.Diagnostics.Tracing.TraceEvent.dll",
    "Microsoft.Diagnostics.FastSerialization.dll",
    "OSExtensions.dll",
    "LICENSE-perfview.txt")) {
    Assert-True (Test-Path (Join-Path $dist $name)) "Datei fehlt in dist: $name"
}

Write-Host "Classification: Sprachschluessel"
$languageText = Get-Content -LiteralPath $languagesFile -Raw
foreach ($key in @(
    "Menu.Classification",
    "Classification.Unavailable",
    "UsageWindow.RowIntranetDownload",
    "UsageWindow.RowIntranetUpload",
    "UsageWindow.RowInternetDownload",
    "UsageWindow.RowInternetUpload",
    "UsageWindow.RowIntranetTotal",
    "UsageWindow.RowInternetTotal",
    "UsageWindow.RowTotalUpload",
    "UsageWindow.RowTotalDownload",
    "UsageWindow.RowTotalSum",
    "UsageWindow.TabOverview",
    "UsageWindow.TabDaily",
    "UsageWindow.TabWeekly",
    "UsageWindow.PeriodFormat",
    "UsageWindow.ColumnToday")) {
    $count = ([regex]::Matches($languageText, "(?m)^" + [regex]::Escape($key) + "=")).Count
    Assert-True ($count -eq 4) "Sprachschluessel '$key' muss in genau 4 Abschnitten stehen (gefunden: $count)."
}

Write-Host "Classification: Erfassungsprozess"
$testOutput = Join-Path $root "_build_staging\capture-tests"
New-Item -ItemType Directory -Force -Path $testOutput | Out-Null
$compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$testExe = Join-Path $testOutput "TrafficView.CaptureTests.exe"
& $compiler /nologo /target:exe /optimize+ /out:$testExe /reference:System.dll /reference:System.Core.dll /reference:System.Management.dll `
    (Join-Path $root 'Capture\NetworkState.cs') (Join-Path $root 'Capture\NdisPacketParser.cs') `
    (Join-Path $root 'Capture\NdisTrafficCounter.cs') (Join-Path $PSScriptRoot 'TrafficView.CaptureTests.cs')
Assert-True ($LASTEXITCODE -eq 0) "Capture-Tests konnten nicht kompiliert werden."
& $testExe
Assert-True ($LASTEXITCODE -eq 0) "Capture-Tests fehlgeschlagen."
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "  Kein Administrator: ETW-Start wird uebersprungen."
    Write-Host "Classification: OK (eingeschraenkt)"
    exit 0
}

$pipeName = "TrafficViewTest_" + [guid]::NewGuid().ToString("N")
$server = New-Object System.IO.Pipes.NamedPipeServerStream(
    $pipeName,
    [System.IO.Pipes.PipeDirection]::InOut,
    1,
    [System.IO.Pipes.PipeTransmissionMode]::Byte,
    [System.IO.Pipes.PipeOptions]::Asynchronous)
$process = Start-Process -FilePath $captureExe -ArgumentList @("--pipe", $pipeName, "--parent", $PID) -PassThru -WindowStyle Hidden
Assert-True ($server.WaitForConnectionAsync().Wait(15000)) "Timeout beim Verbinden des Erfassungsprozesses."
$reader = New-Object System.IO.StreamReader($server)

function Read-CaptureLine {
    $read = $reader.ReadLineAsync()
    Assert-True ($read.Wait(10000)) "Timeout beim Lesen des Erfassungsprozesses."
    return $read.Result
}

$ready = Read-CaptureLine
Assert-True ($ready -eq "READY") "Erfassungsprozess meldet nicht READY (erste Zeile: $ready)."

$snapshot = Read-CaptureLine
while ($snapshot -like "H;*" -or $snapshot -like "D;*") {
    if ($snapshot -like "H;*") {
        Assert-True ($snapshot.Split(';').Length -eq 6) "Ungueltige Erfassungsdiagnose: $snapshot"
    } else {
        Assert-True ($snapshot.Split(';').Length -eq 4) "Ungueltige Verbrauchsdiagnose: $snapshot"
    }
    $snapshot = Read-CaptureLine
}
Assert-True ($snapshot -like "S;*") "Erfassungsprozess liefert keinen Zaehlerstand (Zeile: $snapshot)."
$parts = $snapshot.Split(";")
Assert-True ($parts.Length -eq 8) "Zaehlerstand hat nicht 8 Felder: $snapshot"

$command = New-Object System.IO.StreamWriter($server)
$command.AutoFlush = $true
$command.WriteLine('STOP')
$finalSnapshot = $false
do {
    $line = Read-CaptureLine
    Assert-True ($null -ne $line -and $line -notlike 'ERROR;*') "Finaler Erfassungsabschluss fehlgeschlagen: $line"
    if ($line -like 'S;*') { $finalSnapshot = $true }
} while ($line -ne 'STOP')
Assert-True $finalSnapshot "Kein abschliessender Zaehlerstand nach STOP."
$server.Dispose()
if (-not $process.WaitForExit(8000)) {
    $process.Kill()
    throw "Erfassungsprozess wurde nach Pipe-Ende nicht beendet."
}

$process.WaitForExit()
$process.Refresh()
Assert-True ($process.HasExited) "Erfassungsprozess laeuft nach Pipe-Ende weiter."

Start-Sleep -Seconds 1
$sessionPattern = "TrafficViewCapture-" + $process.Id
$remaining = logman query -ets 2>&1 | Select-String -Pattern ([regex]::Escape($sessionPattern))
Assert-True (-not $remaining) "ETW-Sitzung wurde nicht entfernt: $sessionPattern"

Write-Host "Classification: OK"
exit 0




