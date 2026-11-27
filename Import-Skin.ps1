param(
    [Parameter(Mandatory = $true)]
    [string]$SourceSkinDirectory,

    [Parameter(Mandatory = $false)]
    [string]$TargetSkinId = "",

    [Parameter(Mandatory = $false)]
    [switch]$ReplaceExisting
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$skinsRoot = Join-Path $root "Skins"
. (Join-Path $root "SkinValidation.ps1")

if (-not (Test-Path $skinsRoot)) {
    New-Item -ItemType Directory -Force -Path $skinsRoot | Out-Null
}

$resolvedSource = (Resolve-Path $SourceSkinDirectory).Path
Test-SkinDirectory -SkinDirectoryPath $resolvedSource

$skinMetadata = Get-SkinMetadata -SkinDirectoryPath $resolvedSource
$targetLeafName = if (-not [string]::IsNullOrWhiteSpace($TargetSkinId)) {
    $TargetSkinId.Trim()
} else {
    Get-SkinFolderNameFromFallback -Value $skinMetadata.DisplayNameFallback
}

if ($targetLeafName -notmatch '^[A-Za-z0-9_-]{1,64}$') {
    throw "Ungueltige Skin-ID '$targetLeafName'. Erlaubt sind A-Z, a-z, 0-9, _ und - (maximal 64 Zeichen)."
}

$targetDirectory = Join-Path $skinsRoot $targetLeafName

if ((Test-Path $targetDirectory) -and -not $ReplaceExisting.IsPresent) {
    throw "Ziel-Skin existiert bereits: $targetDirectory. Verwende -ReplaceExisting zum Ueberschreiben."
}

# Vorhandenen Skin nicht loeschen, sondern beiseitelegen: schlaegt der Import fehl,
# wird der alte Stand zurueckgeholt.
$backupDirectory = $null
if (Test-Path $targetDirectory) {
    $backupDirectory = Join-Path $skinsRoot ($targetLeafName + ".backup-" + [Guid]::NewGuid().ToString("N"))
    Move-Item -LiteralPath $targetDirectory -Destination $backupDirectory
}

$temporaryDirectory = Join-Path $skinsRoot ($targetLeafName + ".import-" + [Guid]::NewGuid().ToString("N"))
Copy-Item -Path $resolvedSource -Destination $temporaryDirectory -Recurse -Force

try {
    Test-SkinDirectory -SkinDirectoryPath $temporaryDirectory
    Move-Item -LiteralPath $temporaryDirectory -Destination $targetDirectory
}
catch {
    if (Test-Path $temporaryDirectory) {
        Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
    }

    if ($backupDirectory -and (Test-Path $backupDirectory) -and -not (Test-Path $targetDirectory)) {
        Move-Item -LiteralPath $backupDirectory -Destination $targetDirectory
    }

    throw
}

if ($backupDirectory -and (Test-Path $backupDirectory)) {
    Remove-Item -LiteralPath $backupDirectory -Recurse -Force
}

Write-Host "Skin importiert:" $targetDirectory
