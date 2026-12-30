<#
.SYNOPSIS
    Checks that two sets captured with the same code look identical, so differences in a before and after comparison come only from the UI.

.DESCRIPTION
    Compares every PNG of two label folders pixel by pixel (ScreenshotDiff.cs, tolerance per channel) and fails when any image differs at all.
    Capture the two sets on the same code first, for example with mode focused and a few states, using two labels:

        $env:HAPPIE_SCREENSHOT_MODE = "focused"; $env:HAPPIE_SCREENSHOT_STATES = "confirm-modal-housemate,donut-chart-info-open,day-plan-history,cook-ratio-ring"
        $env:HAPPIE_SCREENSHOT_LABEL = "determinism-a"; dotnet test --project Happie.E2ETests --filter-trait "Category=Screenshots"
        $env:HAPPIE_SCREENSHOT_LABEL = "determinism-b"; dotnet test --project Happie.E2ETests --filter-trait "Category=Screenshots"
        ./tools/screenshots/Test-ScreenshotDeterminism.ps1 -Feature dark-mode -LabelA determinism-a -LabelB determinism-b
#>
[CmdletBinding()]
param(
    [string]$Feature = 'dark-mode',
    [Parameter(Mandatory = $true)][string]$LabelA,
    [Parameter(Mandatory = $true)][string]$LabelB,
    [int]$Tolerance = 0
)

$ErrorActionPreference = 'Stop'
$root = Join-Path (Split-Path (Split-Path $PSScriptRoot)) "artifacts/$Feature-screenshots"
Add-Type -Path (Join-Path $PSScriptRoot 'ScreenshotDiff.cs') -ReferencedAssemblies 'System.Drawing'

$files = Get-ChildItem (Join-Path $root $LabelA) -Filter *.png
if ($files.Count -eq 0) { throw "No images in label $LabelA." }

$differences = 0
foreach ($file in $files) {
    $other = Join-Path (Join-Path $root $LabelB) $file.Name
    if (-not (Test-Path $other)) { Write-Host "MISSING in $LabelB : $($file.Name)"; $differences++; continue }

    $result = [ScreenshotDiff]::Compare($file.FullName, $other, $Tolerance, $null)
    if ($result[0] -gt 0) {
        Write-Host ("DIFFERS {0}: {1} of {2} pixels ({3:N3} percent)" -f $file.Name, $result[0], $result[1], (100.0 * $result[0] / $result[1]))
        $differences++
    }
}

Write-Host "$($files.Count) images compared, $differences differ."
if ($differences -gt 0) { exit 1 }
