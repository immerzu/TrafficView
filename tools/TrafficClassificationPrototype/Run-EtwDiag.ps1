param([switch]$Elevated)

$ErrorActionPreference = "Stop"
$toolRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$exePath = Join-Path $toolRoot "bin\TrafficClassificationPrototype.exe"
$workRoot = Join-Path $env:TEMP "TrafficClassificationDiag"
$outputPath = Join-Path $workRoot "diag.out"

function Test-IsAdministrator {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-IsAdministrator)) {
    $arguments = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $PSCommandPath, "-Elevated")
    $process = Start-Process -FilePath "powershell.exe" -ArgumentList $arguments -Verb RunAs -WindowStyle Minimized -Wait -PassThru
    exit $process.ExitCode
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
& $exePath --realtime --seconds 5 --json (Join-Path $workRoot "diag.json") *> $outputPath
exit $LASTEXITCODE

