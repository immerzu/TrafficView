param(
    [switch]$Elevated
)

$ErrorActionPreference = "Stop"

$toolRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$exePath = Join-Path $toolRoot "bin\TrafficClassificationPrototype.exe"
$workRoot = Join-Path $env:TEMP "TrafficClassificationAcceptance"
$summaryPath = Join-Path $workRoot "acceptance-summary.json"
$logPath = Join-Path $workRoot "acceptance.log"
$jsonPath = Join-Path $workRoot "result.json"
$csvPath = Join-Path $workRoot "result.csv"
$uploadFile = Join-Path $workRoot "upload-test.bin"

function Test-IsAdministrator {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-IsAdministrator)) {
    if ($Elevated) {
        throw "Die Erhoehung ist fehlgeschlagen; das Skript laeuft weiterhin ohne Administratorrechte."
    }

    Write-Host "Administratorrechte erforderlich. Ein UAC-Dialog wird geoeffnet; bitte bestaetigen."
    $arguments = @(
        "-NoProfile",
        "-ExecutionPolicy", "Bypass",
        "-File", $PSCommandPath,
        "-Elevated"
    )
    $process = Start-Process -FilePath "powershell.exe" -ArgumentList $arguments -Verb RunAs -WindowStyle Minimized -Wait -PassThru
    exit $process.ExitCode
}

if (-not (Test-Path -LiteralPath $exePath)) {
    throw "Prototyp nicht gefunden: $exePath (zuerst build.ps1 ausfuehren)."
}

# Erhoehtes Fenster sofort minimieren, damit die Arbeit nicht verdeckt wird.
try {
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class MinimizeWindowHelper { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow); }'
    $windowHandle = (Get-Process -Id $PID).MainWindowHandle
    if ($windowHandle -ne [IntPtr]::Zero) {
        [MinimizeWindowHelper]::ShowWindow($windowHandle, 6) | Out-Null
    }
}
catch {
}
New-Item -ItemType Directory -Force -Path  | Out-Null
Remove-Item -LiteralPath $summaryPath, $jsonPath, $csvPath, $logPath -Force -ErrorAction SilentlyContinue
Start-Transcript -Path $logPath -Force | Out-Null

$port = 18080
$listenerProcess = $null
$collector = $null
$exitCode = 0

try {
    Write-Host "Netzwerk vor dem Test erfassen ..."
    $before = @(Get-NetAdapterStatistics | Where-Object { $_.ReceivedBytes -gt 0 } |
        Select-Object Name, ReceivedBytes, SentBytes)

    $lanIp = (Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -like "192.168.*" } |
        Select-Object -First 1).IPAddress
    if ([string]::IsNullOrWhiteSpace($lanIp)) {
        throw "Keine LAN-Adresse (192.168.x) gefunden."
    }

    Write-Host "Lokaler HTTP-Server auf Port $port (LAN $lanIp) ..."
    $listenerScriptPath = Join-Path $workRoot "listener.ps1"
    $listenerScript = @"
param([int]`$Port, [int]`$Bytes)
Add-Type -AssemblyName System.Net
`$listener = New-Object System.Net.HttpListener
`$listener.Prefixes.Add("http://+:`$Port/")
`$listener.Start()
`$payload = New-Object byte[] `$Bytes
while (`$true) {
    try { `$context = `$listener.GetContext() } catch { break }
    try {
        `$context.Response.ContentLength64 = `$payload.Length
        `$context.Response.OutputStream.Write(`$payload, 0, `$payload.Length)
        `$context.Response.OutputStream.Close()
    } catch { }
}
"@
    Set-Content -LiteralPath $listenerScriptPath -Value $listenerScript -Encoding UTF8
    $listenerProcess = Start-Process -FilePath "powershell.exe" `
        -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $listenerScriptPath, "-Port", $port, "-Bytes", (8 * 1024 * 1024)) `
        -PassThru -WindowStyle Hidden

    $listenerReady = $false
    for ($attempt = 0; $attempt -lt 15; $attempt++) {
        Start-Sleep -Milliseconds 400
        try {
            $probe = New-Object System.Net.Sockets.TcpClient
            $probe.Connect("127.0.0.1", $port)
            $probe.Close()
            $listenerReady = $true
            break
        }
        catch {
        }
    }

    if (-not $listenerReady) {
        throw "Der lokale HTTP-Server ist nicht erreichbar."
    }

    [System.IO.File]::WriteAllBytes($uploadFile, (New-Object byte[] (2 * 1024 * 1024)))

    Write-Host "Prototyp startet (12 Sekunden ETL-Auswertung) ..."
    $collector = Start-Process -FilePath $exePath `
        -ArgumentList @("--collect", "--seconds", "12", "--json", $jsonPath, "--csv", $csvPath) `
        -NoNewWindow -PassThru `
        -RedirectStandardOutput (Join-Path $workRoot "collector.out") `
        -RedirectStandardError (Join-Path $workRoot "collector.err")

    Start-Sleep -Seconds 3

    Write-Host "Intranet und Internet parallel ..."
    $intranetJob = Start-Job -ArgumentList $lanIp, $port -ScriptBlock {
        param($ip, $p)
        try {
            $response = Invoke-WebRequest -Uri ("http://{0}:{1}/test.bin" -f $ip, $p) -UseBasicParsing -TimeoutSec 30
            return $response.RawContentLength
        }
        catch {
            return -1
        }
    }

    $internetResponse = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=8000000" -UseBasicParsing -TimeoutSec 20
    $internetOutput = $internetResponse.RawContentLength
    $intranetBytes = Receive-Job -Job $intranetJob -Wait -AutoRemoveJob

    Write-Host "Internet-Upload ..."
    $uploadBytes = [System.IO.File]::ReadAllBytes($uploadFile)
    $uploadResponse = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__up" -Method Post -Body $uploadBytes -UseBasicParsing -TimeoutSec 20
    $uploadOutput = $uploadBytes.Length

    Write-Host "IPv6-Download ..."
    $ipv6Output = 0
    $ipv6Client = New-Object System.Net.Sockets.TcpClient
    try {
        $ipv6Task = $ipv6Client.ConnectAsync("2606:4700:4700::1111", 443)
        if ($ipv6Task.Wait(3000)) { $ipv6Output = 1 }
    } catch { }
    finally { $ipv6Client.Close() }

    Write-Host "UDP/DNS und Router-TCP ..."
    try { Resolve-DnsName -Name example.com -Server 192.168.1.1 -Type A -DnsOnly -QuickTimeout -ErrorAction SilentlyContinue | Out-Null } catch { }
    try { Resolve-DnsName -Name example.com -Server 1.1.1.1 -Type A -DnsOnly -QuickTimeout -ErrorAction SilentlyContinue | Out-Null } catch { }
    $routerClient = New-Object System.Net.Sockets.TcpClient
    try {
        $connectTask = $routerClient.ConnectAsync("192.168.1.1", 80)
        $connectTask.Wait(2000) | Out-Null
    } catch { }
    finally { $routerClient.Close() }

    Write-Host "Warte auf den Prototyp ..."
    $collector.WaitForExit()
    $exitCode = $collector.ExitCode

    $after = @(Get-NetAdapterStatistics | Where-Object { $_.ReceivedBytes -gt 0 } |
        Select-Object Name, ReceivedBytes, SentBytes)

    $receivedDelta = 0L
    $sentDelta = 0L
    foreach ($item in $after) {
        $previous = $before | Where-Object { $_.Name -eq $item.Name } | Select-Object -First 1
        if ($null -ne $previous) {
            $receivedDelta += [long]($item.ReceivedBytes - $previous.ReceivedBytes)
            $sentDelta += [long]($item.SentBytes - $previous.SentBytes)
        }
    }

    $summary = [PSCustomObject]@{
        dateUtc = (Get-Date).ToUniversalTime().ToString("o")
        administrator = $true
        lanIp = $lanIp
        collectorExitCode = $exitCode
        intranetDownloadBytes = [long]$intranetBytes
        internetDownloadBytes = [long]$internetOutput
        internetUploadBytes = [long]$uploadOutput
        ipv6TcpReachable = [long]$ipv6Output
        adapterReceivedDelta = $receivedDelta
        adapterSentDelta = $sentDelta
        resultJson = $jsonPath
    }

    $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    Write-Host "Zusammenfassung: $summaryPath"
}
catch {
    Write-Error $_
    $exitCode = 5
}
finally {
    if ($null -ne $listenerProcess) {
        Stop-Process -Id $listenerProcess.Id -Force -ErrorAction SilentlyContinue
    }

    try { logman stop "TrafficClassificationPrototype" -ets | Out-Null } catch { }
    Remove-Item -LiteralPath $uploadFile -Force -ErrorAction SilentlyContinue

    Stop-Transcript | Out-Null
}

exit $exitCode



