$ErrorActionPreference = "Stop"

# Deterministische Regressionstests fuer die GDI+-Schutzfunktionen (N-65) und die
# Rechteck-/Winkel-Normalisierung (N-52, N-53, N-60). Geprueft wird die echte
# Produktassembly; es wird kein Code nachgebaut.

$repoRoot = Split-Path -Parent $PSScriptRoot
$exePath = Join-Path $repoRoot "dist\TrafficView.exe"

if (-not (Test-Path -LiteralPath $exePath)) {
    throw "Produktassembly nicht gefunden: $exePath (zuerst build.ps1 ausfuehren)."
}

Add-Type -AssemblyName System.Drawing

$assembly = [System.Reflection.Assembly]::LoadFrom($exePath)
$formType = $assembly.GetType("TrafficView.TrafficPopupForm")
if ($null -eq $formType) {
    throw "Typ TrafficView.TrafficPopupForm wurde in der Assembly nicht gefunden."
}

$staticFlags = [System.Reflection.BindingFlags]::Static -bor `
    [System.Reflection.BindingFlags]::NonPublic -bor `
    [System.Reflection.BindingFlags]::Public

$failures = New-Object System.Collections.Generic.List[string]
$checks = 0

function Get-StaticMethod {
    param([string]$Name)

    $method = $formType.GetMethod($Name, $staticFlags)
    if ($null -eq $method) {
        throw "Methode '$Name' wurde nicht gefunden."
    }

    return $method
}

function Assert-Equal {
    param($Expected, $Actual, [string]$Message)

    $script:checks++
    if ($Expected -ne $Actual) {
        $script:failures.Add(("{0} Erwartet='{1}' Tatsaechlich='{2}'" -f $Message, $Expected, $Actual))
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Message)

    $script:checks++
    if (-not $Condition) {
        $script:failures.Add($Message)
    }
}

$sweepMethod = Get-StaticMethod "NormalizeArcSweepAngle"
$boundsMethod = Get-StaticMethod "GetStableArcBounds"
$angleMethod = Get-StaticMethod "NormalizeArcAngle"
$strokeMethod = Get-StaticMethod "NormalizeStrokeWidth"
$inflateMethod = Get-StaticMethod "InflateRectangle"

# --- 1. Sweep-Untergrenze (Ursache des DrawArc-OutOfMemory) ------------------
$sweepCases = @(
    @{ Input = [single]0.05; Expected = [single]0.5 },
    @{ Input = [single]0.0; Expected = [single]0.5 },
    @{ Input = [single]0.4; Expected = [single]0.5 },
    @{ Input = [single]0.5; Expected = [single]0.5 },
    @{ Input = [single]12.3; Expected = [single]12.25 },
    @{ Input = [single]359.9; Expected = [single]360.0 },
    @{ Input = [single]::NaN; Expected = [single]0.5 },
    @{ Input = [single]::PositiveInfinity; Expected = [single]0.5 }
)

foreach ($case in $sweepCases) {
    $actual = [single]$sweepMethod.Invoke($null, @($case.Input))
    Assert-Equal $case.Expected $actual ("NormalizeArcSweepAngle({0}) muss den Wert liefern." -f $case.Input)
}

# Systematisch: jeder Sweep von 0 bis 360 Grad in 0,01-Grad-Schritten muss
# mindestens 0,5 Grad ergeben (sonst ist der GDI+-Fehler wieder erreichbar).
$minimumViolation = 0
$maximumViolation = 0
$gridViolation = 0
for ($step = 0; $step -le 36000; $step++) {
    $value = [single]($step / 100.0)
    $normalized = [single]$sweepMethod.Invoke($null, @($value))
    if ($normalized -lt 0.5) { $minimumViolation++ }
    if ($normalized -gt 360.0) { $maximumViolation++ }
    $quarter = [Math]::Round($normalized * 4.0)
    if ([Math]::Abs(($normalized * 4.0) - $quarter) -gt 0.0001) { $gridViolation++ }
}

Assert-Equal 0 $minimumViolation "Kein normalisierter Sweep darf unter 0,5 Grad liegen."
Assert-Equal 0 $maximumViolation "Kein normalisierter Sweep darf 360 Grad ueberschreiten."
Assert-Equal 0 $gridViolation "Jeder normalisierte Sweep muss auf 0,25 Grad gerundet sein."

# --- 2. Rechteck-Normalisierung mit ungueltigen Werten ----------------------
$rectType = [System.Drawing.RectangleF]
$invalidRect = New-Object System.Drawing.RectangleF ([single]::NaN), 20.5, 57, 57
$invalidResult = [System.Drawing.RectangleF]$boundsMethod.Invoke($null, @($invalidRect))
Assert-True ([System.Drawing.RectangleF]::Empty -eq $invalidResult) "NaN-Grenzen muessen RectangleF.Empty ergeben."

$validRect = New-Object System.Drawing.RectangleF ([single]107.3), ([single]20.3), ([single]57), ([single]57)
$stableRect = [System.Drawing.RectangleF]$boundsMethod.Invoke($null, @($validRect))
Assert-Equal ([single]107.5) $stableRect.Left "Die linke Kante muss auf ein halbes Pixel ausgerichtet werden."
Assert-Equal ([single]20.5) $stableRect.Top "Die obere Kante muss auf ein halbes Pixel ausgerichtet werden."
Assert-True ($stableRect.Width -ge 1.0) "Die Breite muss mindestens ein Pixel betragen."
Assert-True ($stableRect.Height -ge 1.0) "Die Hoehe muss mindestens ein Pixel betragen."

$infiniteRect = New-Object System.Drawing.RectangleF ([single]::PositiveInfinity), 1, 1, 1
$infiniteResult = [System.Drawing.RectangleF]$boundsMethod.Invoke($null, @($infiniteRect))
Assert-True ([System.Drawing.RectangleF]::Empty -eq $infiniteResult) "Unendliche Grenzen muessen RectangleF.Empty ergeben."

# --- 3. Winkel, Strichstaerke, Aufblaeen ------------------------------------
Assert-Equal ([single]0.0) ([single]$angleMethod.Invoke($null, @([single]::NaN))) "NaN-Winkel muessen zu 0 werden."
Assert-Equal ([single]12.25) ([single]$angleMethod.Invoke($null, @([single]12.3))) "Winkel muessen auf 0,25 Grad gerundet werden."
Assert-Equal ([single]0.5) ([single]$strokeMethod.Invoke($null, @([single]0.1))) "Strichstaerken muessen mindestens 0,5 betragen."
Assert-Equal ([single]0.5) ([single]$strokeMethod.Invoke($null, @([single]::NaN))) "Ungueltige Strichstaerken muessen 0,5 ergeben."

$shrinkSource = [System.Drawing.RectangleF](New-Object System.Drawing.RectangleF 2.5, 2.5, 5, 5)
$shrinkArguments = New-Object "object[]" 2
$shrinkArguments[0] = $shrinkSource
$shrinkArguments[1] = [single]-3.0
$shrunk = [System.Drawing.RectangleF]$inflateMethod.Invoke($null, $shrinkArguments)
$shrunkCenterX = $shrunk.Left + ($shrunk.Width / 2.0)
Assert-True ([Math]::Abs($shrunkCenterX - 5.0) -lt 0.01) "Ein geklemmtes Rechteck muss um seinen Mittelpunkt (5,0) zentriert bleiben."

$growSource = [System.Drawing.RectangleF](New-Object System.Drawing.RectangleF 10, 10, 20, 20)
$growArguments = New-Object "object[]" 2
$growArguments[0] = $growSource
$growArguments[1] = [single]5.0
$grown = [System.Drawing.RectangleF]$inflateMethod.Invoke($null, $growArguments)
Assert-Equal ([single]5.0) $grown.Left "Aufblaehen muss den Ursprung verschieben."
Assert-Equal ([single]30.0) $grown.Width "Aufblaehen muss die Breite erweitern."

# --- 4. GDI+-Grenze direkt belegen (umgebungsabhaengig) --------------------
$bitmap = New-Object System.Drawing.Bitmap 200, 200
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$pen = $null
$smallArcThrows = $false
$minimumArcThrows = $false

try {
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 200, 60, 60)), ([single]11)
    $arcBounds = New-Object System.Drawing.RectangleF ([single]20.5), ([single]20.5), ([single]57), ([single]57)

    try {
        $graphics.DrawArc($pen, $arcBounds, [single]0, [single]0.05)
    } catch [System.OutOfMemoryException] {
        $smallArcThrows = $true
    }

    try {
        $graphics.DrawArc($pen, $arcBounds, [single]0, [single]0.5)
    } catch [System.OutOfMemoryException] {
        $minimumArcThrows = $true
    }
} finally {
    if ($null -ne $pen) { $pen.Dispose() }
    $graphics.Dispose()
    $bitmap.Dispose()
}

Assert-True (-not $minimumArcThrows) "Ein Bogen mit 0,5 Grad darf keinen GDI+-Fehler ausloesen (auf dieser Maschine)."

if (-not $smallArcThrows) {
    Write-Host "Hinweis: Der 0,05-Grad-Bogen loest auf dieser Maschine kein OutOfMemory aus; die Untergrenze bleibt trotzdem durchgesetzt."
}

# --- 5. Skalierung im Ringpfad (DUP-039) -----------------------------------
# Der Taskbar-Ring darf DPI nicht ohne den Popup-/Taskbar-Skalierungsfaktor
# anwenden: sonst weicht genau ein Ringmass bei PopupScale ungleich 100 Prozent ab.
$ringsSource = Get-Content -LiteralPath (Join-Path $repoRoot "src\TrafficPopupForm.Rings.cs") -Raw
Assert-True ($ringsSource -notmatch 'DpiHelper\.Scale\s*\(') "Der Ringpfad darf DpiHelper.Scale nicht direkt verwenden (PopupScale/TaskbarScale fehlen dann)."
Assert-True ($ringsSource -match 'ScaleFloat\(TaskbarIntegratedDownloadRingOutwardExpansion\)') "Der Taskbar-Ring muss die Auswaertsdehnung ueber ScaleFloat skalieren."

# --- 6. Ergebnis ------------------------------------------------------------
if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Host ("FEHLER: " + $failure) -ForegroundColor Red
    }

    throw ("{0} von {1} Rendering-Pruefungen fehlgeschlagen." -f $failures.Count, $checks)
}

Write-Host ("Rendering-Pruefungen bestanden ({0} Pruefungen)." -f $checks)
