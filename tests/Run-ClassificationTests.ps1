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
    [System.IO.Pipes.PipeDirection]::In,
    1,
    [System.IO.Pipes.PipeTransmissionMode]::Byte,
    [System.IO.Pipes.PipeOptions]::Asynchronous)
$process = Start-Process -FilePath $captureExe -ArgumentList @("--pipe", $pipeName, "--parent", $PID) -PassThru -NoNewWindow
$server.WaitForConnection()
$reader = New-Object System.IO.StreamReader($server)

$ready = $reader.ReadLine()
Assert-True ($ready -eq "READY") "Erfassungsprozess meldet nicht READY (erste Zeile: $ready)."

$snapshot = $reader.ReadLine()
Assert-True ($snapshot -like "S;*") "Erfassungsprozess liefert keinen Zaehlerstand (Zeile: $snapshot)."
$parts = $snapshot.Split(";")
Assert-True ($parts.Length -eq 8) "Zaehlerstand hat nicht 8 Felder: $snapshot"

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




