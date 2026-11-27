# Gemeinsame Release-Hilfen fuer Create-PortableRelease.ps1 und portable-release.ps1.
# Vereinheitlicht die frueheren Kopien (DUP-009), ohne die unterschiedlichen Ablaeufe
# der beiden Skripte zu veraendern.

function Get-FullPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    return [System.IO.Path]::GetFullPath($Path)
}

function Assert-PathIsInside {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ParentPath,

        [Parameter(Mandatory = $true)]
        [string]$ChildPath,

        [Parameter(Mandatory = $false)]
        [string]$Description = "Pfad"
    )

    $fullParentPath = Get-FullPath -Path $ParentPath
    $fullChildPath = Get-FullPath -Path $ChildPath

    if (-not $fullParentPath.EndsWith([System.IO.Path]::DirectorySeparatorChar.ToString())) {
        $fullParentPath += [System.IO.Path]::DirectorySeparatorChar
    }

    if (-not $fullChildPath.StartsWith($fullParentPath, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description liegt ausserhalb des erwarteten Basisordners: $fullChildPath"
    }
}

function Get-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$BasePath,

        [Parameter(Mandatory = $true)]
        [string]$ChildPath
    )

    $baseFullPath = Get-FullPath -Path $BasePath
    if (-not $baseFullPath.EndsWith([System.IO.Path]::DirectorySeparatorChar.ToString())) {
        $baseFullPath += [System.IO.Path]::DirectorySeparatorChar
    }

    $baseUri = New-Object System.Uri($baseFullPath)
    $childUri = New-Object System.Uri((Get-FullPath -Path $ChildPath))
    return [System.Uri]::UnescapeDataString($baseUri.MakeRelativeUri($childUri).ToString()).Replace("/", [System.IO.Path]::DirectorySeparatorChar)
}

function ConvertTo-ZipPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    return ($Path -replace '\\', '/').Trim([char]'/')
}

function Get-CurrentGitCommit {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectRoot
    )

    try {
        $commit = & git -C $ProjectRoot rev-parse HEAD 2>$null
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($commit)) {
            return ($commit | Select-Object -First 1).Trim()
        }
    }
    catch {
    }

    return "unknown"
}

function New-ReleaseManifest {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReleaseDirectory,

        [Parameter(Mandatory = $true)]
        [string]$Version,

        [Parameter(Mandatory = $true)]
        [string]$ProjectRoot
    )

    $manifestPath = Join-Path $ReleaseDirectory "release-manifest.json"
    $fileEntries = @(
        Get-ChildItem -LiteralPath $ReleaseDirectory -Recurse -File -Force |
            Where-Object {
                -not ([string]::Equals(
                    (Get-FullPath -Path $_.FullName),
                    (Get-FullPath -Path $manifestPath),
                    [System.StringComparison]::OrdinalIgnoreCase))
            } |
            Sort-Object FullName |
            ForEach-Object {
                $relativePath = Get-RelativePath -BasePath $ReleaseDirectory -ChildPath $_.FullName
                [PSCustomObject]@{
                    path = ConvertTo-ZipPath -Path $relativePath
                    bytes = $_.Length
                    sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                }
            }
    )

    $manifest = [PSCustomObject]@{
        app = "TrafficView"
        version = $Version
        commit = Get-CurrentGitCommit -ProjectRoot $ProjectRoot
        createdUtc = (Get-Date).ToUniversalTime().ToString("o")
        files = $fileEntries
    }

    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
}

function Get-TrafficViewReadmeVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ReadmePath
    )

    if (-not (Test-Path -LiteralPath $ReadmePath)) {
        return "dev"
    }

    $firstLine = Get-Content -LiteralPath $ReadmePath -TotalCount 1
    if ($firstLine -match "^#\s+TrafficView\s+(.+?)\s*$") {
        return $Matches[1].Trim()
    }

    return "dev"
}

function Get-TrafficViewAssemblyVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourceDirectory
    )

    $versionMatch = Get-ChildItem -LiteralPath $SourceDirectory -Filter "*.cs" -File |
        Sort-Object Name |
        Select-String -Pattern 'AssemblyVersion\("(?<Version>\d+\.\d+\.\d+)\.\d+"\)' |
        Select-Object -First 1

    if (-not $versionMatch -or -not $versionMatch.Matches[0].Groups["Version"].Success) {
        throw "AssemblyVersion wurde im Quellcode nicht gefunden: $SourceDirectory"
    }

    return $versionMatch.Matches[0].Groups["Version"].Value
}
