$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

function Invoke-CheckedScript {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [string]$ScriptPath
    )

    if (-not (Test-Path -LiteralPath $ScriptPath)) {
        throw "Test-Schritt '$Name' wurde nicht gefunden: $ScriptPath"
    }

    Write-Host ""
    Write-Host "== $Name =="
    & powershell -NoProfile -ExecutionPolicy Bypass -File $ScriptPath
    if ($LASTEXITCODE -ne 0) {
        throw "Test-Schritt '$Name' ist fehlgeschlagen."
    }
}

Invoke-CheckedScript -Name "Build" -ScriptPath (Join-Path $repoRoot "build.ps1")
Invoke-CheckedScript -Name "Classification tests" -ScriptPath (Join-Path $PSScriptRoot "Run-ClassificationTests.ps1")
Invoke-CheckedScript -Name "Smoke tests" -ScriptPath (Join-Path $PSScriptRoot "Run-SmokeTests.ps1")
Invoke-CheckedScript -Name "Rendering tests" -ScriptPath (Join-Path $PSScriptRoot "Run-RenderingTests.ps1")
Invoke-CheckedScript -Name "Popup display tests" -ScriptPath (Join-Path $PSScriptRoot "Run-PopupDisplayTests.ps1")
Invoke-CheckedScript -Name "Taskbar placement tests" -ScriptPath (Join-Path $PSScriptRoot "Run-TaskbarPlacementTests.ps1")
Invoke-CheckedScript -Name "Build user data tests" -ScriptPath (Join-Path $PSScriptRoot "Run-BuildUserDataTests.ps1")
Invoke-CheckedScript -Name "Tooling script tests" -ScriptPath (Join-Path $PSScriptRoot "Run-ToolingScriptTests.ps1")
Invoke-CheckedScript -Name "Release script tests" -ScriptPath (Join-Path $PSScriptRoot "Run-ReleaseScriptTests.ps1")
Invoke-CheckedScript -Name "Release failure tests" -ScriptPath (Join-Path $PSScriptRoot "Run-ReleaseFailureTests.ps1")
Invoke-CheckedScript -Name "Release safety tests" -ScriptPath (Join-Path $PSScriptRoot "Run-ReleaseSafetyTests.ps1")

Write-Host ""
Write-Host "All tests passed."

