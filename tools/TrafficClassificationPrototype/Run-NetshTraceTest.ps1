param(
    [string]$IntranetPeer = "192.168.1.31",
    [int]$IntranetPort = 80,
    [string]$WorkRoot = (Join-Path $env:TEMP "TrafficNetshTest"),
    [string]$Etl2PcapngPath = (Join-Path $env:TEMP "etl2pcapng.exe")
)

$ErrorActionPreference = "Stop"

# Messaufbau nach bewaehrtem Verfahren (NetWorx/ntopng):
#  - Erfassung auf physischen Adaptern (netsh trace capturetype=physical)
#  - virtuelle Adapter (VPN-Tunnel, TAP) werden nicht als lokale Adresse verwendet
#  - Intranet = Ziel im lokalen Subnetz des physischen Adapters, alles andere Internet
#  - VPN-Huelle zaehlt als Internet (kein Verwerfen)
#  - Auswertung mit PacketDotNet auf dem pcapng von Microsoft etl2pcapng

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$classifier = Join-Path $root "bin\PcapClassifier.exe"
$logPath = Join-Path $WorkRoot "run.log"
$summaryPath = Join-Path $WorkRoot "summary.json"
$errorPath = Join-Path $WorkRoot "error.txt"

$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Dieses Skript braucht eine bereits als Administrator geoeffnete PowerShell."
    Write-Host "Befehl:"
    Write-Host ("  powershell -NoProfile -ExecutionPolicy Bypass -File `"" + $PSCommandPath + "`" -IntranetPeer " + $IntranetPeer)
    exit 2
}

if (-not (Test-Path $classifier)) { throw "Classifier fehlt: $classifier (build-pcap.ps1 ausfuehren)" }
if (-not (Test-Path $Etl2PcapngPath)) { throw "etl2pcapng fehlt: $Etl2PcapngPath" }

New-Item -ItemType Directory -Force -Path $WorkRoot | Out-Null
Remove-Item -LiteralPath $logPath, $summaryPath, $errorPath -Force -ErrorAction SilentlyContinue
try { Start-Transcript -Path $logPath -Force | Out-Null } catch { Write-Host ("Transcript nicht verfuegbar: " + $_.Exception.Message) }

function Get-AdapterStatisticsSnapshot {
    $result = @{}
    foreach ($adapter in Get-NetAdapter -Physical -ErrorAction SilentlyContinue) {
        $statistics = $adapter | Get-NetAdapterStatistics -ErrorAction SilentlyContinue
        if ($statistics) {
            $result[$adapter.Name] = [PSCustomObject]@{
                receivedBytes = [long]$statistics.ReceivedBytes
                sentBytes = [long]$statistics.SentBytes
                receivedPackets = [long]$statistics.ReceivedUnicastPackets
                sentPackets = [long]$statistics.SentUnicastPackets
            }
        }
    }
    return $result
}

function Get-Delta([long]$After, [long]$Before) {
    $value = $After - $Before
    if ($value -lt 0) { return 0 }
    return $value
}

function Invoke-TestPhase {
    param(
        [string]$Name,
        [scriptblock]$Action
    )

    Write-Host ("=== Phase " + $Name + " ===")
    $etl = Join-Path $WorkRoot ($Name + ".etl")
    $pcap = Join-Path $WorkRoot ($Name + ".pcapng")
    $json = Join-Path $WorkRoot ($Name + ".json")
    Remove-Item -LiteralPath $etl, $pcap, $json -Force -ErrorAction SilentlyContinue

    $statsBefore = Get-AdapterStatisticsSnapshot

    & netsh trace start capture=yes capturetype=physical tracefile="$etl" maxsize=256 filemode=single overwrite=yes report=no | Out-Null
    if ($LASTEXITCODE -ne 0) { throw ("netsh trace start fehlgeschlagen (Exit " + $LASTEXITCODE + ") in Phase " + $Name) }

    Start-Sleep -Seconds 1
    $testData = & $Action
    Start-Sleep -Seconds 2

    & netsh trace stop | Out-Null
    $stopExit = $LASTEXITCODE
    Write-Host ("netsh trace stop: Exit " + $stopExit)
    if ($stopExit -ne 0) { throw ("netsh trace stop fehlgeschlagen (Exit " + $stopExit + ") in Phase " + $Name) }

    $statsAfter = Get-AdapterStatisticsSnapshot

    if (-not (Test-Path $etl)) { throw ("ETL fehlt nach Phase " + $Name + ": " + $etl) }

    & $Etl2PcapngPath $etl $pcap | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $pcap)) {
        throw ("etl2pcapng fehlgeschlagen (Exit " + $LASTEXITCODE + ") in Phase " + $Name)
    }

    $physicalNames = (Get-NetAdapter -Physical | Select-Object -ExpandProperty Name) -join ";"
    & $classifier --pcap $pcap --json $json --physical-adapters $physicalNames | Out-Host
    if ($LASTEXITCODE -ne 0) { throw ("Classifier fehlgeschlagen (Exit " + $LASTEXITCODE + ") in Phase " + $Name) }

    $counted = Get-Content -LiteralPath $json -Raw | ConvertFrom-Json

    $adapterDeltas = [ordered]@{}
    foreach ($adapterName in $statsAfter.Keys) {
        if (-not $statsBefore.ContainsKey($adapterName)) { continue }
        $adapterDeltas[$adapterName] = [PSCustomObject]@{
            receivedBytes = Get-Delta $statsAfter[$adapterName].receivedBytes $statsBefore[$adapterName].receivedBytes
            sentBytes = Get-Delta $statsAfter[$adapterName].sentBytes $statsBefore[$adapterName].sentBytes
        }
    }

    $result = [PSCustomObject]@{
        phase = $Name
        testData = $testData
        counted = $counted
        adapterDeltas = $adapterDeltas
        etlBytes = (Get-Item -LiteralPath $etl).Length
        pcapngBytes = (Get-Item -LiteralPath $pcap).Length
    }

    # Keine dauerhafte Speicherung von Mitschnitten (ETL, pcapng, CAB).
    Remove-Item -LiteralPath $etl, $pcap, (Join-Path $WorkRoot ($Name + ".cab")) -Force -ErrorAction SilentlyContinue
    return $result
}

try {
    # 1. Keine fremde Erfassungssitzung anfassen.
    $statusBefore = (& netsh trace show status 2>&1 | Out-String).Trim()
    if ($statusBefore -notmatch "Derzeit wird keine|Es ist keine|No trace session|not running") {
        throw ("Es laeuft bereits eine netsh-Ablaufverfolgung; nichts veraendert. Status: " + $statusBefore)
    }
    Write-Host ("Status vor Start: " + $statusBefore)

    $physicalNames = (Get-NetAdapter -Physical | Select-Object -ExpandProperty Name) -join ";"
    Write-Host ("Physische Adapter: " + $physicalNames)

    $defaultRoute = Get-NetRoute -DestinationPrefix "0.0.0.0/0" -ErrorAction Stop |
        Sort-Object RouteMetric | Select-Object -First 1
    $internetAdapter = Get-NetAdapter -InterfaceIndex $defaultRoute.InterfaceIndex
    $lanAddress = Get-NetIPAddress -InterfaceIndex $internetAdapter.InterfaceIndex -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -notlike "169.254.*" } | Select-Object -First 1
    if (-not $lanAddress) { throw "Keine IPv4-Adresse auf dem Internet-Adapter." }
    Write-Host ("Internet-Adapter: " + $internetAdapter.Name + ", lokal " + $lanAddress.IPAddress + "/" + $lanAddress.PrefixLength)

    $results = New-Object System.Collections.Generic.List[object]

    # Phase 1: Intranet (Download 10 x 277 Byte, Upload 512 KB roh)
    $results.Add((Invoke-TestPhase -Name "intranet" -Action {
        $downloadTotal = 0L
        $downloadOk = 0
        for ($i = 0; $i -lt 10; $i++) {
            try {
                $response = Invoke-WebRequest -Uri ("http://{0}:{1}/" -f $IntranetPeer, $IntranetPort) -UseBasicParsing -TimeoutSec 5
                $downloadTotal += $response.RawContentLength
                $downloadOk++
            }
            catch {
                Write-Host ("Intranet-Download " + $i + " fehlgeschlagen: " + $_.Exception.Message)
            }
        }

        $uploadTotal = 0L
        $udpClient = New-Object System.Net.Sockets.UdpClient
        try {
            $endpoint = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Parse($IntranetPeer)), 9
            $datagram = New-Object byte[] 1200
            for ($i = 0; $i -lt 512; $i++) {
                $null = $udpClient.Send($datagram, $datagram.Length, $endpoint)
            }
            $uploadTotal = 512 * $datagram.Length
        }
        catch {
            Write-Host ("Intranet-Upload fehlgeschlagen: " + $_.Exception.Message)
        }
        finally {
            $udpClient.Close()
        }

        return [PSCustomObject]@{
            downloadBytes = $downloadTotal
            downloadRequestsOk = $downloadOk
            uploadBytes = $uploadTotal
        }
    }))

    # Phase 2: Internet ueber VPN
    $results.Add((Invoke-TestPhase -Name "internet" -Action {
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

        return [PSCustomObject]@{
            downloadBytes = $downloadTotal
            uploadBytes = $uploadTotal
        }
    }))

    # Phase 3: gleichzeitig lokal und extern
    $results.Add((Invoke-TestPhase -Name "parallel" -Action {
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

    $summary = [PSCustomObject]@{
        dateUtc = (Get-Date).ToUniversalTime().ToString("o")
        tools = [PSCustomObject]@{
            netshTrace = $statusBefore
            etl2pcapng = (& $Etl2PcapngPath 2>&1 | Select-Object -First 1)
            classifier = "PacketDotNet 1.0.0"
        }
        internetAdapter = $internetAdapter.Name
        localAddress = ("{0}/{1}" -f $lanAddress.IPAddress, $lanAddress.PrefixLength)
        physicalAdapters = $physicalNames
        intranetPeer = ("{0}:{1}" -f $IntranetPeer, $IntranetPort)
        phases = $results
    }

    $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    $summary | ConvertTo-Json -Depth 8 | Write-Host
    Write-Host ("Ergebnis: " + $summaryPath)
}
catch {
    ($_ | Out-String) | Set-Content -LiteralPath $errorPath -Encoding UTF8
    Write-Host ("FEHLER: " + $_.Exception.Message)
    exit 5
}
finally {
    try { & netsh trace stop | Out-Null } catch { }
    try { Stop-Transcript | Out-Null } catch { }
}


