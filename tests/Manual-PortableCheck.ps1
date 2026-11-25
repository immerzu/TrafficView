param(
    [string]$OutputRoot = (Join-Path $env:TEMP "TrafficViewPortableCheck"),
    [switch]$SkipTraffic
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class WindowFinder
{
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static List<RECT> GetVisibleRects(uint processId)
    {
        List<RECT> result = new List<RECT>();
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint owner;
            GetWindowThreadProcessId(hWnd, out owner);
            if (owner == processId && IsWindowVisible(hWnd))
            {
                RECT rect;
                if (GetWindowRect(hWnd, out rect) &&
                    rect.Right - rect.Left >= 60 &&
                    rect.Bottom - rect.Top >= 40)
                {
                    result.Add(rect);
                }
            }

            return true;
        }, IntPtr.Zero);
        return result;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    public static RECT GetLargestVisibleRect(uint processId)
    {
        RECT best = new RECT();
        long bestArea = 0;
        List<RECT> rects = GetVisibleRects(processId);
        foreach (RECT rect in rects)
        {
            long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
            if (area > bestArea)
            {
                bestArea = area;
                best = rect;
            }
        }

        return best;
    }

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    public static IntPtr GetOverlayHandle(uint processId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint owner;
            GetWindowThreadProcessId(hWnd, out owner);
            if (owner != processId || !IsWindowVisible(hWnd))
            {
                return true;
            }

            System.Text.StringBuilder title = new System.Text.StringBuilder(256);
            GetWindowText(hWnd, title, title.Capacity);
            if (title.ToString() == "TrafficView")
            {
                found = hWnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static RECT GetOverlayRect(uint processId)
    {
        RECT best = new RECT();
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint owner;
            GetWindowThreadProcessId(hWnd, out owner);
            if (owner != processId || !IsWindowVisible(hWnd))
            {
                return true;
            }

            System.Text.StringBuilder title = new System.Text.StringBuilder(256);
            GetWindowText(hWnd, title, title.Capacity);
            if (title.ToString() == "TrafficView")
            {
                RECT rect;
                if (GetWindowRect(hWnd, out rect) && rect.Right > rect.Left && rect.Bottom > rect.Top)
                {
                    best = rect;
                    return false;
                }
            }

            return true;
        }, IntPtr.Zero);
        return best;
    }
}
'@

$repoRoot = Split-Path -Parent $PSScriptRoot
$distPath = Join-Path $repoRoot "dist"
$appPath = Join-Path $OutputRoot "app"
$shotPath = Join-Path $OutputRoot "screenshots"

if (Test-Path -LiteralPath $OutputRoot) {
    Remove-Item -LiteralPath $OutputRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $appPath, $shotPath | Out-Null

foreach ($file in @(
    "TrafficView.exe",
    "TrafficView.exe.config",
    "TrafficView.languages.ini",
    "TrafficView.portable",
    "Manual.txt",
    "README.md",
    "LOLO-SOFT_00_SW.png"
)) {
    Copy-Item -LiteralPath (Join-Path $distPath $file) -Destination $appPath -Force
}

Copy-Item -LiteralPath (Join-Path $distPath "DisplayModeAssets") -Destination (Join-Path $appPath "DisplayModeAssets") -Recurse -Force

$exePath = Join-Path $appPath "TrafficView.exe"
$settingsPath = Join-Path $appPath "TrafficView.settings.ini"
$usagePath = Join-Path $appPath "Verbrauch.txt"

function Write-TestSettings {
    param([string]$DisplayMode, [int]$TaskbarIntegration = 0, [int]$TransparencyPercent = 10)

    $lines = @(
        "AdapterId=__AUTO__",
        "AdapterName=Automatisch",
        "LanguageCode=de",
        "PopupDisplayMode=$DisplayMode",
        "PopupSectionMode=Both",
        "PopupScalePercent=100",
        "TransparencyPercent=$TransparencyPercent",
        "TaskbarIntegrationEnabled=$TaskbarIntegration",
        "RotatingMeterGlossEnabled=1",
        "ActivityBorderGlowEnabled=0",
        "InitialLanguagePromptHandled=1",
        "InitialCalibrationPromptHandled=1",
        "CalibrationPeakBytesPerSecond=1048576",
        "CalibrationDownloadPeakBytesPerSecond=1048576",
        "CalibrationUploadPeakBytesPerSecond=524288"
    )

    Set-Content -LiteralPath $settingsPath -Value $lines -Encoding ASCII
}

function Start-App {
    $process = Start-Process -FilePath $exePath -WorkingDirectory $appPath -PassThru
    Start-Sleep -Seconds 4
    return $process
}

function Save-WindowShot {
    param([int]$ProcessId, [string]$Name)

    $rects = [WindowFinder]::GetVisibleRects([uint32]$ProcessId)
    if ($rects.Count -eq 0) {
        return $null
    }

    # Das Popup sitzt standardmaessig unten rechts; ein fixer Ausschnitt ist
    # robuster als die Fenstersuche (das Overlay ist ein layered window ohne Titel).
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $width = 320
    $height = 200
    $left = $screen.Right - $width - 20
    $top = $screen.Bottom - $height - 20
    if ($width -le 0 -or $height -le 0) {
        return $null
    }

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($left, $top, 0, 0, (New-Object System.Drawing.Size $width, $height))
        $path = Join-Path $shotPath ($Name + ".png")
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        return $path
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

function Get-ImageVariance {
    param([string]$Path)

    $bitmap = New-Object System.Drawing.Bitmap $Path
    try {
        $samples = 0
        $sum = 0.0
        $sumSquares = 0.0
        for ($y = 0; $y -lt $bitmap.Height; $y++) {
            for ($x = 0; $x -lt $bitmap.Width; $x++) {
                $color = $bitmap.GetPixel($x, $y)
                $value = ($color.R + $color.G + $color.B) / 3.0
                $sum += $value
                $sumSquares += ($value * $value)
                $samples++
            }
        }

        $mean = $sum / $samples
        return ($sumSquares / $samples) - ($mean * $mean)
    }
    finally {
        $bitmap.Dispose()
    }
}

$report = New-Object System.Collections.Generic.List[string]
$report.Add("TrafficView Portable-Pruefung")
$report.Add("Ausgabe: $OutputRoot")
$report.Add("")

try {
    foreach ($mode in @("Standard", "MiniGraph", "MiniSoft", "Simple", "SimpleBlue")) {
        Write-TestSettings -DisplayMode $mode
        $process = Start-App
        try {
            $shot = Save-WindowShot -ProcessId $process.Id -Name ("modus-" + $mode)
            if ($null -eq $shot) {
                $report.Add(("Modus {0}: kein sichtbares Fenster" -f $mode))
            }
            else {
                $report.Add(("Modus {0}: laeuft={1}, Fenster-Screenshot={2}, Varianz={3:N1}" -f $mode, (-not $process.HasExited), (Split-Path -Leaf $shot), (Get-ImageVariance -Path $shot)))
            }
        }
        finally {
            if (-not $process.HasExited) {
                Stop-Process -Id $process.Id -Force
                $process.WaitForExit(5000) | Out-Null
            }
        }

        Start-Sleep -Milliseconds 700
    }

    # Instanzschutz
    Write-TestSettings -DisplayMode "Standard"
    $first = Start-App
    try {
        $second = Start-Process -FilePath $exePath -WorkingDirectory $appPath -PassThru
        Start-Sleep -Seconds 3
        $secondRunning = -not $second.HasExited
        $report.Add(("Instanzschutz: erste laeuft={0}, zweite laeuft nach 3 s={1} (erwartet: blockiert)" -f (-not $first.HasExited), $secondRunning))
        if ($secondRunning) {
            Stop-Process -Id $second.Id -Force
            $second.WaitForExit(5000) | Out-Null
        }

        Start-Sleep -Seconds 3
        $report.Add(("Verbrauchsdatei nach 7 s Laufzeit vorhanden={0}" -f (Test-Path -LiteralPath $usagePath)))
    }
    finally {
        if (-not $first.HasExited) {
            Stop-Process -Id $first.Id -Force
            $first.WaitForExit(5000) | Out-Null
        }
    }

    # Erneuter Start
    Write-TestSettings -DisplayMode "Standard"
    $restart = Start-App
    try {
        $shot = Save-WindowShot -ProcessId $restart.Id -Name "neustart"
        $report.Add(("Erneuter Start: laeuft={0}, Screenshot={1}" -f (-not $restart.HasExited), ($null -ne $shot)))
    }
    finally {
        if (-not $restart.HasExited) {
            Stop-Process -Id $restart.Id -Force
            $restart.WaitForExit(5000) | Out-Null
        }
    }

    # Taskleistenintegration
    Write-TestSettings -DisplayMode "Standard" -TaskbarIntegration 1
    $taskbar = Start-App
    try {
        $shot = Save-WindowShot -ProcessId $taskbar.Id -Name "taskleiste"
        $report.Add(("Taskleistenintegration: laeuft={0}, eigenes Fenster sichtbar={1}" -f (-not $taskbar.HasExited), ($null -ne $shot)))
    }
    finally {
        if (-not $taskbar.HasExited) {
            Stop-Process -Id $taskbar.Id -Force
            $taskbar.WaitForExit(5000) | Out-Null
        }
    }

    # Transparenz
    Write-TestSettings -DisplayMode "Standard" -TransparencyPercent 0
    $transparent = Start-App
    try {
        $shot = Save-WindowShot -ProcessId $transparent.Id -Name "transparenz-0"
        $report.Add(("Transparenz 0 Prozent: laeuft={0}, Fenster sichtbar={1}" -f (-not $transparent.HasExited), ($null -ne $shot)))
    }
    finally {
        if (-not $transparent.HasExited) {
            Stop-Process -Id $transparent.Id -Force
            $transparent.WaitForExit(5000) | Out-Null
        }
    }

    # Traffic und Verbrauch
    if (-not $SkipTraffic) {
        Write-TestSettings -DisplayMode "Standard"
        $trafficProcess = Start-App
        try {
            Start-Sleep -Seconds 2
            $downloaded = 0
            try {
                $response = Invoke-WebRequest -Uri "https://speed.cloudflare.com/__down?bytes=20000000" -UseBasicParsing -TimeoutSec 60
                $downloaded = $response.RawContentLength
            }
            catch {
                $report.Add("Traffic-Erzeugung fehlgeschlagen: " + $_.Exception.Message)
            }

            Start-Sleep -Seconds 8
            $shot = Save-WindowShot -ProcessId $trafficProcess.Id -Name "traffic"
            $report.Add(("Traffic: geladen={0} Bytes, Fenster-Screenshot={1}, Verbrauchsdatei={2}" -f $downloaded, ($null -ne $shot), (Test-Path -LiteralPath $usagePath)))
        }
        finally {
            if (-not $trafficProcess.HasExited) {
                Stop-Process -Id $trafficProcess.Id -Force
                $trafficProcess.WaitForExit(5000) | Out-Null
            }
        }
    }
}
finally {
    $logPath = Join-Path $appPath "TrafficView\Logs\TrafficView.log"
    if (Test-Path -LiteralPath $logPath) {
        $report.Add("")
        $report.Add("Log-Auszug:")
        foreach ($logLine in @(Get-Content -LiteralPath $logPath -Tail 12)) {
            $report.Add([string]$logLine)
        }
    }

    $report | Set-Content -LiteralPath (Join-Path $OutputRoot "report.txt") -Encoding UTF8
    $report | ForEach-Object { Write-Host $_ }
}
