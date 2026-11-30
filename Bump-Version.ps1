param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [switch]$AllowDirtyWorkingTree
)

$ErrorActionPreference = "Stop"

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version muss im Format Major.Minor.Patch angegeben werden, z. B. 1.4.39."
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$readmePath = Join-Path $root "README.md"
$readmeEnPath = Join-Path $root "README_EN.md"
$manualPath = Join-Path $root "Manual.txt"
$assemblyInfoPath = Join-Path $root "src\AssemblyInfo.cs"
$distributionReadmePath = Join-Path $root "dist\README.md"
$distributionManualPath = Join-Path $root "dist\Manual.txt"
$assemblyVersion = $Version + ".0"

if (-not $AllowDirtyWorkingTree) {
    $gitStatus = & git -C $root status --porcelain 2>$null
    if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace(($gitStatus -join ""))) {
        throw "Arbeitsbaum ist nicht sauber. Bitte erst committen oder -AllowDirtyWorkingTree bewusst setzen."
    }
}

function Get-CurrentAssemblyVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Datei fuer Versionsupdate nicht gefunden: $Path"
    }

    $content = [System.IO.File]::ReadAllText($Path)
    if ($content -notmatch 'AssemblyVersion\("(?<Version>\d+\.\d+\.\d+)\.\d+"\)') {
        throw "Aktuelle Version konnte nicht aus '$Path' gelesen werden."
    }

    return $Matches["Version"]
}

function Update-VersionReferences {
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Content,

        [Parameter(Mandatory = $true)]
        [string]$OldVersion,

        [Parameter(Mandatory = $true)]
        [string]$NewVersion
    )

    $escapedOldVersion = [System.Text.RegularExpressions.Regex]::Escape($OldVersion)

    $content = $Content -replace ("(?m)^# TrafficView " + $escapedOldVersion + "\s*$"), ("# TrafficView " + $NewVersion)
    $content = $content -replace ("TrafficView_Portable_" + $escapedOldVersion), ("TrafficView_Portable_" + $NewVersion)
    $content = $content -replace ("-Version " + $escapedOldVersion), ("-Version " + $NewVersion)
    return $content
}

function Update-ManualReferences {
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Content,

        [Parameter(Mandatory = $true)]
        [string]$OldVersion,

        [Parameter(Mandatory = $true)]
        [string]$NewVersion
    )

    return $Content -replace ("(?m)^TrafficView " + [System.Text.RegularExpressions.Regex]::Escape($OldVersion) + "\b"), ("TrafficView " + $NewVersion)
}

$currentVersion = Get-CurrentAssemblyVersion -Path $assemblyInfoPath
if ($currentVersion -eq $Version) {
    throw "Die Version $Version ist bereits gesetzt."
}

$pendingWrites = @()

function Add-PendingWrite {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$UpdatedContent
    )

    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $hasByteOrderMark = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF

    $script:pendingWrites += @{
        Path = $Path
        Original = [System.IO.File]::ReadAllText($Path)
        Updated = $UpdatedContent
        HasByteOrderMark = $hasByteOrderMark
    }
}

if (Test-Path -LiteralPath $readmePath) {
    $content = [System.IO.File]::ReadAllText($readmePath)
    $updated = Update-VersionReferences -Content $content -OldVersion $currentVersion -NewVersion $Version
    if ($updated -eq $content) {
        throw "README.md enthaelt die bisherige Version $currentVersion nicht."
    }

    Add-PendingWrite -Path $readmePath -UpdatedContent $updated
}

if (Test-Path -LiteralPath $readmeEnPath) {
    $content = [System.IO.File]::ReadAllText($readmeEnPath)
    $updated = Update-VersionReferences -Content $content -OldVersion $currentVersion -NewVersion $Version
    if ($updated -eq $content) {
        throw "README_EN.md enthaelt die bisherige Version $currentVersion nicht."
    }

    Add-PendingWrite -Path $readmeEnPath -UpdatedContent $updated
}

if (Test-Path -LiteralPath $manualPath) {
    $content = [System.IO.File]::ReadAllText($manualPath)
    $updated = Update-ManualReferences -Content $content -OldVersion $currentVersion -NewVersion $Version
    if ($updated -eq $content) {
        throw "Manual.txt enthaelt die bisherige Version $currentVersion nicht."
    }

    Add-PendingWrite -Path $manualPath -UpdatedContent $updated
}

$assemblyContent = [System.IO.File]::ReadAllText($assemblyInfoPath)
$assemblyContent = $assemblyContent -replace 'AssemblyVersion\("\d+\.\d+\.\d+\.\d+"\)', "AssemblyVersion(`"$assemblyVersion`")"
$assemblyContent = $assemblyContent -replace 'AssemblyFileVersion\("\d+\.\d+\.\d+\.\d+"\)', "AssemblyFileVersion(`"$assemblyVersion`")"
Add-PendingWrite -Path $assemblyInfoPath -UpdatedContent $assemblyContent

$captureAssemblyInfoPath = Join-Path $repoRoot "Capture\AssemblyInfo.cs"
if (Test-Path -LiteralPath $captureAssemblyInfoPath) {
    $captureContent = [System.IO.File]::ReadAllText($captureAssemblyInfoPath)
    $captureContent = $captureContent -replace 'AssemblyVersion\("\d+\.\d+\.\d+\.\d+"\)', "AssemblyVersion(`"$assemblyVersion`")"
    $captureContent = $captureContent -replace 'AssemblyFileVersion\("\d+\.\d+\.\d+\.\d+"\)', "AssemblyFileVersion(`"$assemblyVersion`")"
    Add-PendingWrite -Path $captureAssemblyInfoPath -UpdatedContent $captureContent
}

# Verteilkopien im Ausgabeordner mitziehen, damit der naechste Build nichts Altes zeigt.
if (Test-Path -LiteralPath $distributionReadmePath) {
    $content = [System.IO.File]::ReadAllText($distributionReadmePath)
    $updated = Update-VersionReferences -Content $content -OldVersion $currentVersion -NewVersion $Version
    if ($updated -ne $content) {
        Add-PendingWrite -Path $distributionReadmePath -UpdatedContent $updated
    }
}

if (Test-Path -LiteralPath $distributionManualPath) {
    $content = [System.IO.File]::ReadAllText($distributionManualPath)
    $updated = Update-ManualReferences -Content $content -OldVersion $currentVersion -NewVersion $Version
    if ($updated -ne $content) {
        Add-PendingWrite -Path $distributionManualPath -UpdatedContent $updated
    }
}

$written = @()

try {
    foreach ($entry in $pendingWrites) {
        $encoding = New-Object System.Text.UTF8Encoding($entry.HasByteOrderMark)
        [System.IO.File]::WriteAllText($entry.Path, $entry.Updated, $encoding)
        $written += $entry
    }
}
catch {
    foreach ($entry in $written) {
        $encoding = New-Object System.Text.UTF8Encoding($entry.HasByteOrderMark)
        [System.IO.File]::WriteAllText($entry.Path, $entry.Original, $encoding)
    }

    throw
}

Write-Host "TrafficView-Version aktualisiert auf $assemblyVersion"

