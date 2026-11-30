param(
    [string]$IntranetPeer = "192.168.1.31",
    [int]$IntranetPort = 80
)

$ErrorActionPreference = "Stop"
$source = "F:\001_Coding_Projekte\TrafficView_Moi\TrafficView\dist"
$work = Join-Path $env:TEMP "tvmeasure"
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item $source $work -Recurse
Set-Content (Join-Path $work "TrafficView.capture.ini") "Enabled=1" -Encoding ASCII
Remove-Item (Join-Path $work "Verbrauch_Klassifiziert.txt") -Force -ErrorAction SilentlyContinue

$app = Start-Process -FilePath (Join-Path $work "TrafficView.exe") -PassThru
Start-Sleep -Seconds 6
if ($app.HasExited) { throw "TrafficView wurde nicht gestartet." }

function New-Marker { return (Get-Date).ToUniversalTime().ToString("o") }

$phases = @()

$start = New-Marker
$dl = 0L
$ok = 0
for ($i = 0; $i -lt 10; $i++) {
    try {
        $r = Invoke-WebRequest -Uri ("http://{0}:{1}/" -f $IntranetPeer, $IntranetPort) -UseBasicParsing -TimeoutSec 5
        $dl += $r.RawContentLength
        $ok++
    } catch { }
}
$ul = 0L
$udp = New-Object System.Net.Sockets.UdpClient
$ep = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Parse($IntranetPeer)), 9
$buf = New-Object byte[] 1200
for ($i = 0; $i -lt 512; $i++) { $null = $udp.Send($buf, $buf.Length, $ep) }
$udp.Close()
$ul = 512 * 1200
Start-Sleep -Seconds 4
$phases += [PSCustomObject]@{ name = "intranet"; start = $start; end = (New-Marker); testDownload = $dl; testUpload = $ul; requestsOk = $ok }

$start = New-Marker
$inetDl = 0L
try { $inetDl = (Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=4000000" -UseBasicParsing -TimeoutSec 30).RawContentLength } catch { }
$inetUl = 0L
$payload = New-Object byte[] (1024 * 1024)
try { $null = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__up" -Method Post -Body $payload -UseBasicParsing -TimeoutSec 30; $inetUl = $payload.Length } catch { }
$inet6 = 0L
try { $inet6 = (Invoke-WebRequest -Uri "https://ipv6.google.com/" -UseBasicParsing -TimeoutSec 20).RawContentLength } catch { }
Start-Sleep -Seconds 4
$phases += [PSCustomObject]@{ name = "internet"; start = $start; end = (New-Marker); testDownload = $inetDl; testUpload = $inetUl; testIpv6 = $inet6 }

$start = New-Marker
$job = Start-Job -ScriptBlock {
    param($peer, $port)
    $total = 0L
    for ($i = 0; $i -lt 15; $i++) {
        try {
            $r = Invoke-WebRequest -Uri ("http://{0}:{1}/" -f $peer, $port) -UseBasicParsing -TimeoutSec 5
            $total += $r.RawContentLength
        } catch { }
    }
    return $total
} -ArgumentList $IntranetPeer, $IntranetPort
$parInet = 0L
try { $parInet = (Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=2000000" -UseBasicParsing -TimeoutSec 30).RawContentLength } catch { }
$parIntra = 0L
$parIntra = [long](Receive-Job -Job $job -Wait -AutoRemoveJob)
Start-Sleep -Seconds 4
$phases += [PSCustomObject]@{ name = "parallel"; start = $start; end = (New-Marker); testIntranetDownload = $parIntra; testInternetDownload = $parInet }

$app.Kill()
Start-Sleep -Seconds 5

$path = Join-Path $work "Verbrauch_Klassifiziert.txt"
$lines = Get-Content -LiteralPath $path -ErrorAction SilentlyContinue
$results = @()
foreach ($phase in $phases) {
    $t0 = [DateTime]::Parse($phase.start, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind)
    $t1 = [DateTime]::Parse($phase.end, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind)
    $idl = 0L; $iul = 0L; $ndl = 0L; $nul = 0L
    foreach ($line in $lines) {
        $parts = $line.Split("|")
        if ($parts.Length -ne 6) { continue }
        $t = [DateTime]::Parse($parts[0], [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind)
        if ($t -lt $t0 -or $t -gt $t1) { continue }
        $idl += [long]$parts[2]; $iul += [long]$parts[3]; $ndl += [long]$parts[4]; $nul += [long]$parts[5]
    }
    $results += [PSCustomObject]@{
        phase = $phase.name
        test = $phase
        intranetDownload = $idl
        intranetUpload = $iul
        internetDownload = $ndl
        internetUpload = $nul
    }
}
$results | ConvertTo-Json -Depth 5
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
