param(
    [Parameter(Mandatory = $true)]
    [string]$IntranetPeer,

    [switch]$Elevated
)

$ErrorActionPreference = "Stop"

# Bewaehrtes Verfahren (NetWorx/ntopng):
#  - nur der physische Adapter mit der Default-Route wird erfasst (keine VPN-Doppelzaehlung)
#  - Intranet = Ziel im lokalen Subnetz dieses Adapters; alles andere = Internet
#  - VPN-Huelle zaehlt als Internet, die virtuelle TUN-Schnittstelle wird nicht erfasst
#  - Loopback wird nicht erfasst

$workRoot = Join-Path $env:TEMP "TrafficPktmonTest"
$listPath = Join-Path $workRoot "pktmon-list.txt"
$etlPath = Join-Path $workRoot "capture.etl"
$txtPath = Join-Path $workRoot "capture.txt"
$logPath = Join-Path $workRoot "run.log"
$errorPath = Join-Path $workRoot "error.txt"
$resultPath = Join-Path $workRoot "result.json"

$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Dieses Skript muss in einer bereits als Administrator geoeffneten PowerShell laufen."
    Write-Host "Befehl:"
    Write-Host ("  powershell -NoProfile -ExecutionPolicy Bypass -File `"" + $PSCommandPath + "`" -IntranetPeer " + $IntranetPeer)
    exit 2
}

New-Item -ItemType Directory -Force -Path $workRoot | Out-Null
Remove-Item -LiteralPath $etlPath, $txtPath, $listPath, $logPath, $errorPath, $resultPath -Force -ErrorAction SilentlyContinue
Start-Transcript -Path $logPath -Force -ErrorAction SilentlyContinue | Out-Null

function Test-SameSubnet {
    param(
        [System.Net.IPAddress]$Left,
        [System.Net.IPAddress]$Right,
        [int]$PrefixLength
    )

    if ($Left.AddressFamily -ne $Right.AddressFamily) { return $false }
    $leftBytes = $Left.GetAddressBytes()
    $rightBytes = $Right.GetAddressBytes()
    $fullBytes = [int]($PrefixLength / 8)
    $remainingBits = $PrefixLength % 8
    for ($i = 0; $i -lt $fullBytes; $i++) {
        if ($leftBytes[$i] -ne $rightBytes[$i]) { return $false }
    }
    if ($remainingBits -eq 0) { return $true }
    $mask = (0xFF -shl (8 - $remainingBits)) -band 0xFF
    return (($leftBytes[$fullBytes] -band $mask) -eq ($rightBytes[$fullBytes] -band $mask))
}
try {
    # 1. Physischen Internet-Adapter ueber die Default-Route bestimmen.
    $defaultRoute = Get-NetRoute -DestinationPrefix "0.0.0.0/0" -ErrorAction Stop |
        Sort-Object RouteMetric | Select-Object -First 1
    if (-not $defaultRoute) { throw "Keine IPv4-Default-Route gefunden." }

    $adapter = Get-NetAdapter -InterfaceIndex $defaultRoute.InterfaceIndex -ErrorAction Stop
    Write-Host ("Physischer Adapter: " + $adapter.Name + " (" + $adapter.InterfaceDescription + ", MAC " + $adapter.MacAddress + ")")

    $address = Get-NetIPAddress -InterfaceIndex $adapter.InterfaceIndex -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -notlike "169.254.*" } | Select-Object -First 1
    if (-not $address) { throw "Keine IPv4-Adresse auf dem Adapter." }

    $localPrefix = $address.PrefixLength
    $localIp = [System.Net.IPAddress]::Parse($address.IPAddress)
    Write-Host ("Lokales Subnetz: " + $address.IPAddress + "/" + $localPrefix)

    # 2. Pktmon-Komponente mit dieser MAC-Adresse finden.
    & pktmon list *> $listPath
    $componentId = $null
    foreach ($line in Get-Content -LiteralPath $listPath) {
        if ($line -match '^\s*(\d+)\s+([0-9A-Fa-f-]{17})\s+(.+)$') {
            if ($Matches[2] -ieq $adapter.MacAddress) {
                $componentId = [int]$Matches[1]
                break
            }
        }
    }

    if ($null -eq $componentId) { throw "Keine Pktmon-Komponente fuer MAC $($adapter.MacAddress) gefunden." }
    Write-Host ("Pktmon-Komponente: " + $componentId)

    # 3. Mitschnitt (Header only).
    & pktmon start --capture --comp $componentId --pkt-size 128 --file-name $etlPath --file-size 64
    if ($LASTEXITCODE -ne 0) { throw "pktmon start ist fehlgeschlagen (Exit $LASTEXITCODE)." }
    Write-Host "pktmon start: OK"

    Start-Sleep -Seconds 1

    # 4. Kontrollierte Uebertragungen.
    $intranetDownload = 0
    try {
        $intranetDownload = (Invoke-WebRequest -Uri ("http://{0}/" -f $IntranetPeer) -UseBasicParsing -TimeoutSec 5).RawContentLength
    }
    catch {
        Write-Host ("Intranet-Download fehlgeschlagen: " + $_.Exception.Message)
    }

    $intranetUpload = 0
    $tcpClient = New-Object System.Net.Sockets.TcpClient
    try {
        $connectTask = $tcpClient.ConnectAsync($IntranetPeer, 80)
        if ($connectTask.Wait(3000)) {
            $uploadBody = New-Object byte[] (256 * 1024)
            $stream = $tcpClient.GetStream()
            $stream.Write($uploadBody, 0, $uploadBody.Length)
            $stream.Flush()
            $intranetUpload = $uploadBody.Length
        }
    }
    catch {
        Write-Host ("Intranet-Upload fehlgeschlagen: " + $_.Exception.Message)
    }
    finally {
        $tcpClient.Close()
    }

    $internetDownload = 0
    try {
        $internetDownload = (Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=4000000" -UseBasicParsing -TimeoutSec 20).RawContentLength
    }
    catch {
        Write-Host ("Internet-Download fehlgeschlagen: " + $_.Exception.Message)
    }

    $internetUpload = 0
    try {
        $internetBody = New-Object byte[] (1024 * 1024)
        $null = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__up" -Method Post -Body $internetBody -UseBasicParsing -TimeoutSec 20
        $internetUpload = $internetBody.Length
    }
    catch {
        Write-Host ("Internet-Upload fehlgeschlagen: " + $_.Exception.Message)
    }

    Start-Sleep -Seconds 2
    & pktmon stop
    Write-Host ("pktmon stop: Exit " + $LASTEXITCODE)

    & pktmon etl2txt $etlPath -o $txtPath
    if ($LASTEXITCODE -ne 0) { throw "pktmon etl2txt ist fehlgeschlagen (Exit $LASTEXITCODE)." }

    # 5. Auswertung: nur erfasste Komponente, OriginalSize, Richtung.
    $lines = Get-Content -LiteralPath $txtPath
    $intranetRx = 0L
    $intranetTx = 0L
    $internetRx = 0L
    $internetTx = 0L
    $otherRx = 0L
    $otherTx = 0L
    $packets = 0

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line -notmatch 'PktGroupId .*Richtung (Tx|Rx) .*Komponente (\d+),.*OriginalSize (\d+)') { continue }
        $direction = $Matches[1]
        $component = [int]$Matches[2]
        $size = [int]$Matches[3]
        if ($component -ne $componentId) { continue }

        $isIntranet = $false
        $hasAddress = $false
        for ($j = $i + 1; $j -le [Math]::Min($i + 3, $lines.Count - 1); $j++) {
            if ($lines[$j] -match '(\d+\.\d+\.\d+\.\d+)\.\d+ > (\d+\.\d+\.\d+\.\d+)\.\d+') {
                $source = [System.Net.IPAddress]::Parse($Matches[1])
                $destination = [System.Net.IPAddress]::Parse($Matches[2])
                $remote = if ($direction -eq "Tx") { $destination } else { $source }
                $hasAddress = $true
                $isIntranet = Test-SameSubnet -Left $localIp -Right $remote -PrefixLength $localPrefix
                break
            }

            if ($lines[$j] -match '(?i)([0-9a-f:]{4,})[.:]\d+ > ([0-9a-f:]{4,})[.:]\d+') {
                $parsedSource = $null
                $parsedDestination = $null
                if ([System.Net.IPAddress]::TryParse($Matches[1], [ref]$parsedSource) -and
                    [System.Net.IPAddress]::TryParse($Matches[2], [ref]$parsedDestination)) {
                    $remote = if ($direction -eq "Tx") { $parsedDestination } else { $parsedSource }
                    $hasAddress = $true
                    $isIntranet = Test-SameSubnet -Left $localIp -Right $remote -PrefixLength $localPrefix
                    break
                }
            }
        }

        if (-not $hasAddress) { continue }
        $packets++

        if ($isIntranet) {
            if ($direction -eq "Rx") { $intranetRx += $size } else { $intranetTx += $size }
        }
        elseif ([System.Net.IPAddress]::IsLoopback($remote)) {
            if ($direction -eq "Rx") { $otherRx += $size } else { $otherTx += $size }
        }
        else {
            if ($direction -eq "Rx") { $internetRx += $size } else { $internetTx += $size }
        }
    }

    $result = [PSCustomObject]@{
        dateUtc = (Get-Date).ToUniversalTime().ToString("o")
        adapter = $adapter.Name
        componentId = $componentId
        localSubnet = ("{0}/{1}" -f $address.IPAddress, $localPrefix)
        intranetPeer = $IntranetPeer
        intranetTestDownloadBytes = [long]$intranetDownload
        intranetTestUploadBytes = [long]$intranetUpload
        internetTestDownloadBytes = [long]$internetDownload
        internetTestUploadBytes = [long]$internetUpload
        intranetCapturedDownloadBytes = $intranetRx
        intranetCapturedUploadBytes = $intranetTx
        internetCapturedDownloadBytes = $internetRx
        internetCapturedUploadBytes = $internetTx
        loopbackOrOtherBytes = ($otherRx + $otherTx)
        evaluatedPackets = $packets
        captureEventsLost = "siehe pktmon stop (keine Ereignisse verloren = 0)"
    }

    $result | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $resultPath -Encoding UTF8
    $result | Format-List | Out-String | Write-Host
    Write-Host ("Ergebnis: " + $resultPath)
}
catch {
    ($_ | Out-String) | Set-Content -LiteralPath $errorPath -Encoding UTF8
    Write-Host ("FEHLER: " + $_.Exception.Message)
    exit 5
}
finally {
    try { & pktmon stop | Out-Null } catch { }
    Remove-Item -LiteralPath $etlPath -Force -ErrorAction SilentlyContinue
    # capture.txt bleibt zur Pruefung erhalten.
    Remove-Item -LiteralPath $listPath -Force -ErrorAction SilentlyContinue
    Stop-Transcript | Out-Null
}



