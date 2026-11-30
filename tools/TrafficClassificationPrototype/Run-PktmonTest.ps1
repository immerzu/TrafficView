param([switch]$Elevated)

$ErrorActionPreference = "Stop"

$workRoot = Join-Path $env:TEMP "TrafficPktmonTest"
$listPath = Join-Path $workRoot "pktmon-list.txt"
$etlPath = Join-Path $workRoot "capture.etl"
$txtPath = Join-Path $workRoot "capture.txt"
$logPath = Join-Path $workRoot "run.log"
$errorPath = Join-Path $workRoot "error.txt"
$exePath = "pktmon.exe"

function Test-IsAdministrator {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-IsAdministrator)) {
    if ($Elevated) { throw "Erhoehung fehlgeschlagen." }
    Write-Host "Starte UAC-Dialog ..." 
    $arguments = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $PSCommandPath, "-Elevated")
    try {
        $process = Start-Process -FilePath "powershell.exe" -ArgumentList $arguments -Verb RunAs -Wait -PassThru
        exit $process.ExitCode
    }
    catch {
        Write-Host ("UAC-Start fehlgeschlagen: " + $_.Exception.Message)
        exit 1
    }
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
Remove-Item -LiteralPath $etlPath, $txtPath, $listPath, $logPath -Force -ErrorAction SilentlyContinue
Start-Transcript -Path $logPath -Force | Out-Null

$listenerProcess = $null
$exitCode = 0

try {
    & $exePath list *> $listPath
    Write-Host "pktmon list: Exit $LASTEXITCODE"

    $components = @()
    foreach ($line in Get-Content -LiteralPath $listPath) {
        if ($line -match '^\s*(\d+)\s+(.+)$') {
            $components += [PSCustomObject]@{ Id = [int]$Matches[1]; Name = $Matches[2].Trim() }
        }
    }

    $wlanComponent = $components | Where-Object { $_.Name -match 'MediaTek|WLAN|Wi-Fi|Wireless' } | Select-Object -First 1
    $tunComponent = $components | Where-Object { $_.Name -match 'Mullvad' } | Select-Object -First 1
    if (-not $tunComponent) {
        $tunComponent = $components | Where-Object { $_.Name -match 'TAP-Windows|WireGuard|VPN' } | Select-Object -First 1
    }

    Write-Host ("WLAN-Komponente: " + $(if ($wlanComponent) { "$($wlanComponent.Id) $($wlanComponent.Name)" } else { "nicht gefunden" }))
    Write-Host ("VPN-Komponente: " + $(if ($tunComponent) { "$($tunComponent.Id) $($tunComponent.Name)" } else { "nicht gefunden" }))

    $selector = @()
    if ($wlanComponent) { $selector += [string]$wlanComponent.Id }
    if ($tunComponent) { $selector += [string]$tunComponent.Id }
    if ($selector.Count -eq 0) {
        throw "Keine passenden Netzwerkkomponenten gefunden; siehe $listPath"
    }

    # Header-only: 128 Byte pro Paket, keine Nutzdaten.
    & $exePath start --capture --comp ($selector -join ",") --pkt-size 128 --file-name $etlPath --file-size 64
    Write-Host "pktmon start: Exit $LASTEXITCODE"
    if ($LASTEXITCODE -ne 0) { throw "pktmon start ist fehlgeschlagen." }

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
        -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $listenerScriptPath, "-Port", 18080, "-Bytes", (4 * 1024 * 1024)) `
        -PassThru -WindowStyle Hidden

    Start-Sleep -Seconds 2

    $lanIp = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -like "192.168.*" } | Select-Object -First 1).IPAddress

    Write-Host "Intranet und Internet parallel ..."
    $intranetDeviceBytes = 0
    try {
        $deviceResponse = Invoke-WebRequest -Uri "http://192.168.1.31/" -UseBasicParsing -TimeoutSec 5
        $intranetDeviceBytes = $deviceResponse.RawContentLength
    }
    catch {
    }

    $intranetJob = Start-Job -ArgumentList $lanIp -ScriptBlock {
        param($ip)
        try { (Invoke-WebRequest -Uri ("http://{0}:18080/test.bin" -f $ip) -UseBasicParsing -TimeoutSec 20).RawContentLength } catch { -1 }
    }

    $internetBytes = 0
    try {
        $internetResponse = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=4000000" -UseBasicParsing -TimeoutSec 20
        $internetBytes = $internetResponse.RawContentLength
    }
    catch {
    }

    $intranetBytes = Receive-Job -Job $intranetJob -Wait -AutoRemoveJob

    $uploadBytes = 0
    try {
        $payload = New-Object byte[] (1024 * 1024)
        $uploadResponse = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__up" -Method Post -Body $payload -UseBasicParsing -TimeoutSec 20
        $uploadBytes = $payload.Length
    }
    catch {
    }

    Start-Sleep -Seconds 2
    & $exePath stop
    Write-Host "pktmon stop: Exit $LASTEXITCODE"

    & $exePath etl2txt $etlPath -o $txtPath
    Write-Host "pktmon etl2txt: Exit $LASTEXITCODE; Datei vorhanden=" + (Test-Path -LiteralPath $txtPath)

    $summary = [PSCustomObject]@{
        dateUtc = (Get-Date).ToUniversalTime().ToString("o")
        wlanComponent = if ($wlanComponent) { "$($wlanComponent.Id) $($wlanComponent.Name)" } else { "" }
        vpnComponent = if ($tunComponent) { "$($tunComponent.Id) $($tunComponent.Name)" } else { "" }
        intranetDeviceBytes = [long]$intranetDeviceBytes
        intranetTestBytes = [long]$intranetBytes
        internetTestBytes = [long]$internetBytes
        uploadTestBytes = [long]$uploadBytes
        captureText = $txtPath
    }
    $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $workRoot "summary.json") -Encoding UTF8
    Write-Host "Zusammenfassung: $(Join-Path $workRoot 'summary.json')"
}
catch {
    ($_ | Out-String) | Set-Content -LiteralPath $errorPath -Encoding UTF8
    $exitCode = 5
}
finally {
    try { & $exePath stop | Out-Null } catch { }
    if ($null -ne $listenerProcess) {
        Stop-Process -Id $listenerProcess.Id -Force -ErrorAction SilentlyContinue
    }
    Remove-Item -LiteralPath (Join-Path $workRoot "listener.ps1") -Force -ErrorAction SilentlyContinue
    Stop-Transcript | Out-Null
}

exit $exitCode






