param(
    [string]$IntranetPeer = "192.168.1.31",
    [int]$IntranetPort = 80,
    [string]$WorkRoot = (Join-Path $env:TEMP "TrafficRealtimeTest")
)

$ErrorActionPreference = "Stop"

# Abnahme TV-NET-007: kontinuierliche Echtzeitmessung mit Microsoft TraceEvent.
# Drei Phasen in einem Lauf; die Zaehlerstaende werden ueber die Sekunden-Snapshots
# des Prototyps zugeordnet. Es werden keine Paketinhalte oder IP-Adressen gespeichert.

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "bin\RealtimeNdisPrototype.exe"
$logPath = Join-Path $WorkRoot "run.log"
$jsonPath = Join-Path $WorkRoot "result.json"
$snapPath = Join-Path $WorkRoot "snapshots.csv"
$summaryPath = Join-Path $WorkRoot "summary.json"
$errorPath = Join-Path $WorkRoot "error.txt"

$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Dieses Skript braucht eine bereits als Administrator geoeffnete PowerShell."
    exit 2
}

if (-not (Test-Path $exe)) { throw "Prototyp fehlt: $exe (build-realtime.ps1 ausfuehren)" }

New-Item -ItemType Directory -Force -Path $WorkRoot | Out-Null
Remove-Item -LiteralPath $logPath, $jsonPath, $snapPath, $summaryPath, $errorPath -Force -ErrorAction SilentlyContinue

function Wait-FreshSnapshot {
    param([string]$Path, [int]$TimeoutMilliseconds = 3000)
    $last = Get-LastSnapshot -Path $Path
    $start = [DateTime]::UtcNow
    while (([DateTime]::UtcNow - $start).TotalMilliseconds -lt $TimeoutMilliseconds) {
        Start-Sleep -Milliseconds 100
        $current = Get-LastSnapshot -Path $Path
        if ($null -ne $current -and ($null -eq $last -or $current.timestamp -gt $last.timestamp)) {
            return $current
        }
    }
    return Get-LastSnapshot -Path $Path
}

function Get-EpochMilliseconds {
    $epoch = New-Object DateTime 1970, 1, 1, 0, 0, 0, ([DateTimeKind]::Utc)
    return [long](([DateTime]::UtcNow - $epoch).TotalMilliseconds)
}

function Get-LastSnapshot {
    param([string]$Path)
    if (-not (Test-Path $Path)) { return $null }
    $lines = Get-Content -LiteralPath $Path -ErrorAction SilentlyContinue
    if (-not $lines -or $lines.Count -eq 0) { return $null }
    $parts = $lines[$lines.Count - 1].Split(",")
    if ($parts.Count -lt 7) { return $null }
    return [PSCustomObject]@{
        timestamp = [long]$parts[0]
        intranetDownload = [long]$parts[1]
        intranetUpload = [long]$parts[2]
        internetDownload = [long]$parts[3]
        internetUpload = [long]$parts[4]
        eventsLost = [int]$parts[5]
        cpuMilliseconds = [long]$parts[6]
    }
}

function Get-AdapterSnapshot {
    $result = @{}
    foreach ($adapter in Get-NetAdapter -Physical -ErrorAction SilentlyContinue) {
        $statistics = $adapter | Get-NetAdapterStatistics -ErrorAction SilentlyContinue
        if ($statistics) {
            $result[$adapter.Name] = [PSCustomObject]@{
                receivedBytes = [long]$statistics.ReceivedBytes
                sentBytes = [long]$statistics.SentBytes
            }
        }
    }
    return $result
}

function New-Delta($Start, $End) {
    if ($null -eq $Start -or $null -eq $End) { return $null }
    return [PSCustomObject]@{
        intranetDownloadBytes = [Math]::Max(0, $End.intranetDownload - $Start.intranetDownload)
        intranetUploadBytes = [Math]::Max(0, $End.intranetUpload - $Start.intranetUpload)
        internetDownloadBytes = [Math]::Max(0, $End.internetDownload - $Start.internetDownload)
        internetUploadBytes = [Math]::Max(0, $End.internetUpload - $Start.internetUpload)
    }
}

function Invoke-Phase {
    param(
        [string]$Name,
        [scriptblock]$Action
    )

    Write-Host ("=== Phase " + $Name + " ===")
    $before = Wait-FreshSnapshot -Path $snapPath
    $adapterBefore = Get-AdapterSnapshot
    $testData = & $Action
    Start-Sleep -Seconds 4
    $after = Get-LastSnapshot -Path $snapPath
    $adapterAfter = Get-AdapterSnapshot

    $adapterDeltas = [ordered]@{}
    foreach ($adapterName in $adapterAfter.Keys) {
        if (-not $adapterBefore.ContainsKey($adapterName)) { continue }
        $adapterDeltas[$adapterName] = [PSCustomObject]@{
            receivedBytes = [Math]::Max(0, $adapterAfter[$adapterName].receivedBytes - $adapterBefore[$adapterName].receivedBytes)
            sentBytes = [Math]::Max(0, $adapterAfter[$adapterName].sentBytes - $adapterBefore[$adapterName].sentBytes)
        }
    }

    return [PSCustomObject]@{
        phase = $Name
        testData = $testData
        counted = New-Delta $before $after
        adapterDeltas = $adapterDeltas
    }
}

try {
    $physicalIndexes = (Get-NetAdapter -Physical | Select-Object -ExpandProperty ifIndex) -join ","
    Write-Host ("Physische IfIndex: " + $physicalIndexes)

    $arguments = @(
        "--seconds", "60",
        "--interval", "1",
        "--physical", $physicalIndexes,
        "--json", $jsonPath,
        "--snapshots", $snapPath
    )

    $process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -NoNewWindow -RedirectStandardOutput $logPath
    $ready = $false
    for ($i = 0; $i -lt 20; $i++) {
        Start-Sleep -Milliseconds 500
        if ((Test-Path $logPath) -and ((Get-Content -LiteralPath $logPath -Raw -ErrorAction SilentlyContinue) -match "BEREIT")) {
            $ready = $true
            break
        }
    }
    if (-not $ready) { throw "Prototyp meldet nicht BEREIT." }

    Start-Sleep -Seconds 2

    $results = New-Object System.Collections.Generic.List[object]

    $results.Add((Invoke-Phase -Name "intranet" -Action {
        $downloadTotal = 0L
        $downloadOk = 0
        for ($i = 0; $i -lt 10; $i++) {
            try {
                $response = Invoke-WebRequest -Uri ("http://{0}:{1}/" -f $IntranetPeer, $IntranetPort) -UseBasicParsing -TimeoutSec 5
                $downloadTotal += $response.RawContentLength
                $downloadOk++
            }
            catch {
                Write-Host ("Intranet-Download fehlgeschlagen: " + $_.Exception.Message)
            }
        }

        $uploadTotal = 0L
        $udp = New-Object System.Net.Sockets.UdpClient
        try {
            $endpoint = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Parse($IntranetPeer)), 9
            $datagram = New-Object byte[] 1200
            for ($i = 0; $i -lt 512; $i++) { $null = $udp.Send($datagram, $datagram.Length, $endpoint) }
            $uploadTotal = 512 * $datagram.Length
        }
        catch {
            Write-Host ("Intranet-Upload fehlgeschlagen: " + $_.Exception.Message)
        }
        finally {
            $udp.Close()
        }

        return [PSCustomObject]@{
            downloadBytes = $downloadTotal
            downloadRequestsOk = $downloadOk
            uploadBytes = $uploadTotal
        }
    }))

    $results.Add((Invoke-Phase -Name "internet" -Action {
        $downloadTotal = 0L
        try {
            $downloadTotal = (Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=4000000" -UseBasicParsing -TimeoutSec 30).RawContentLength
        }
        catch {
            Write-Host ("Internet-Download fehlgeschlagen: " + $_.Exception.Message)
        }

        $uploadTotal = 0L
        try {
            $payload = New-Object byte[] (1024 * 1024)
            $null = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__up" -Method Post -Body $payload -UseBasicParsing -TimeoutSec 30
            $uploadTotal = $payload.Length
        }
        catch {
            Write-Host ("Internet-Upload fehlgeschlagen: " + $_.Exception.Message)
        }

        $ipv6Total = 0L
        try {
            $ipv6Total = (Invoke-WebRequest -Uri "https://ipv6.google.com/" -UseBasicParsing -TimeoutSec 20).RawContentLength
        }
        catch {
            Write-Host ("IPv6-Download fehlgeschlagen: " + $_.Exception.Message)
        }

        return [PSCustomObject]@{
            downloadBytes = $downloadTotal
            uploadBytes = $uploadTotal
            ipv6DownloadBytes = $ipv6Total
        }
    }))

    $results.Add((Invoke-Phase -Name "parallel" -Action {
        $job = Start-Job -ScriptBlock {
            param($peer, $port)
            $total = 0L
            for ($i = 0; $i -lt 15; $i++) {
                try {
                    $response = Invoke-WebRequest -Uri ("http://{0}:{1}/" -f $peer, $port) -UseBasicParsing -TimeoutSec 5
                    $total += $response.RawContentLength
                }
                catch { }
            }
            return $total
        } -ArgumentList $IntranetPeer, $IntranetPort

        $internetTotal = 0L
        try {
            $internetTotal = (Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=2000000" -UseBasicParsing -TimeoutSec 30).RawContentLength
        }
        catch {
            Write-Host ("Internet-Download (parallel) fehlgeschlagen: " + $_.Exception.Message)
        }

        $intranetTotal = 0L
        try {
            $intranetTotal = [long](Receive-Job -Job $job -Wait -AutoRemoveJob)
        }
        catch {
            Write-Host ("Intranet-Download (parallel) fehlgeschlagen: " + $_.Exception.Message)
        }

        return [PSCustomObject]@{
            intranetDownloadBytes = $intranetTotal
            internetDownloadBytes = $internetTotal
        }
    }))

    if (-not $process.WaitForExit(60000)) {
        $process.Kill()
        throw "Prototyp wurde nicht rechtzeitig beendet."
    }

    if (-not (Test-Path $jsonPath)) { throw "Ergebnisdatei fehlt: $jsonPath" }
    $result = Get-Content -LiteralPath $jsonPath -Raw | ConvertFrom-Json

    $summary = [PSCustomObject]@{
        dateUtc = (Get-Date).ToUniversalTime().ToString("o")
        physicalIndexes = $physicalIndexes
        intranetPeer = ("{0}:{1}" -f $IntranetPeer, $IntranetPort)
        phases = $results
        total = $result
    }

    $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    $summary | ConvertTo-Json -Depth 8 | Write-Host
    Write-Host ("Ergebnis: " + $summaryPath)

    # Sauberes Beenden und erneutes Starten pruefen.
    Write-Host "=== Neustart-Test ==="
    $restartLog = Join-Path $WorkRoot "restart.log"
    Remove-Item -LiteralPath $restartLog -Force -ErrorAction SilentlyContinue
    $restart = Start-Process -FilePath $exe -ArgumentList @("--seconds", "3", "--interval", "1", "--physical", $physicalIndexes) -PassThru -NoNewWindow -RedirectStandardOutput $restartLog -Wait
    Write-Host ("Neustart Exit: " + $restart.ExitCode)
    Get-Content -LiteralPath $restartLog | Select-Object -Last 6
}
catch {
    ($_ | Out-String) | Set-Content -LiteralPath $errorPath -Encoding UTF8
    Write-Host ("FEHLER: " + $_.Exception.Message)
    if ($process -and -not $process.HasExited) { $process.Kill() }
    exit 5
}




