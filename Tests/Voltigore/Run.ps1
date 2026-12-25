<#
.SYNOPSIS
    Authors the Voltigore's assets in the real project, then films the ported COFVoltigore and COFBabyVoltigore.

.DESCRIPTION
    Two phases:

      1. -Apply (on by default) copies VoltigoreAssets.cs into the real Unity project and runs
         VoltigoreAssets.Apply in batch mode. That is what populates both
         animator controllers with one state per studio sequence, fixes up Voltigore_P and
         VoltigoreBaby_P, and creates the charged bolt’s beam, core and spark materials. These are committed assets, so
         this phase has to touch the real project rather than a throwaway copy.

      2. The video, which runs through Tests/GoldSrcMaps/Run.ps1 -Voltigore. That builds an isolated
         project, packages the gphys bundle, drives the real Think() and writes voltigore.mp4.

    Pass -SkipApply once the assets are authored and you only want the film again.
#>
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [switch]$SkipApply,
    [switch]$ApplyOnly
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }

if (-not $SkipApply) {
    $editor = Join-Path $UnityProject 'Assets/Editor'
    if (-not (Test-Path -LiteralPath $editor -PathType Container)) { throw "No Assets/Editor in $UnityProject." }
    #   #   $fixture = Join-Path $editor 'VoltigoreAssets.cs'
    $staged = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VoltigoreAssets.cs') -Destination $fixture -Force
        $staged = $true
        $log = Join-Path $env:TEMP ('GPhysVoltigoreApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Voltigore assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'VoltigoreAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 900
        if ($process.ExitCode -ne 0) { throw "Authoring the Voltigore assets failed. See $log." }
        Write-Output 'Voltigore assets authored.'
    }
    finally {
        #       if ($staged) {
            Remove-Item -LiteralPath $fixture -Force -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath "$fixture.meta" -Force -ErrorAction SilentlyContinue
        }
    }
}

if ($ApplyOnly) { return }

& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -UnityProject $UnityProject -Unity $Unity -Voltigore
